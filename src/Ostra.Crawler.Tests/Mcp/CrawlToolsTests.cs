using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Api.Authentication;
using Ostra.Crawler.Api.Hosting;
using Ostra.Crawler.Api.Mcp;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Directives;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Ports;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Mcp;

public class CrawlToolsTests : IAsyncLifetime
{
    private const string Key = "mcp-test-key";

    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly FakePageReader _pages = new();
    private readonly FakeContentStore _store = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["DashboardApi:Key"] = Key, ["RateLimiting:CrawlStartPermitsPerMinute"] = "1" });
        builder.Services.AddOstraCrawlerAuth(builder.Configuration);
        builder.Services.AddOstraCrawlerRateLimiting(builder.Configuration);
        builder.Services.AddOstraCrawlerCrawlTools();
        builder.Services.AddSingleton<ICrawlJobRepository>(_jobs);
        builder.Services.AddSingleton<IUrlFrontier>(new FakeUrlFrontier());
        builder.Services.AddSingleton<ICrawlEventPublisher>(new FakeEventPublisher());
        builder.Services.AddSingleton<IJobLinkReader>(new FakeJobLinkReader());
        builder.Services.AddSingleton<IPageReader>(_pages);
        builder.Services.AddSingleton<IContentStore>(_store);
        builder.Services.AddSingleton<IMarkdownPipeline>(new FakeMarkdownPipeline());
        builder.Services.AddSingleton<TimeProvider>(new FakeTimeProvider(TestData.Now));
        builder.Services.AddSingleton(new CrawlLimits());
        builder.Services.AddScoped<CrawlJobService>();
        builder.Services.AddScoped<CrawlContentService>();
        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapOstraCrawlerMcp();
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    private async Task<(HttpStatusCode Status, string Body)> Call(string json, string? key = Key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, McpServiceCollectionExtensions.Route)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        if (key is not null)
        {
            request.Headers.Add(ApiKeyAuthenticationHandler.HeaderName, key);
        }

        var response = await _client.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static string ToolCall(string name, string arguments) =>
        $$$"""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"{{{name}}}","arguments":{{{arguments}}}}}""";

    [Fact]
    public async Task TheEndpointNeedsAnApiKeyAndListsTheThreeTools()
    {
        const string list = """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""";

        var anonymous = await Call(list, key: null);
        var listed = await Call(list);

        anonymous.Status.Should().Be(HttpStatusCode.Unauthorized);
        listed.Body.Should().Contain("start_crawl").And.Contain("get_crawl_status").And.Contain("get_crawl_content");
    }

    [Fact]
    public async Task StartingTwiceWithTheSameConversationReturnsTheSameCrawlAndItsStatusIsReadable()
    {
        var arguments = $$"""{"url":"https://a.example/","conversationId":"{{Guid.NewGuid()}}"}""";

        var first = await Call(ToolCall("start_crawl", arguments));
        var second = await Call(ToolCall("start_crawl", arguments));
        var id = System.Text.RegularExpressions.Regex.Match(first.Body, "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}").Value;
        var status = await Call(ToolCall("get_crawl_status", $$"""{"crawlId":"{{id}}"}"""));

        id.Should().NotBeEmpty();
        second.Body.Should().Contain(id);
        status.Body.Should().Contain("running");
        _jobs.Keyed.Should().ContainSingle();
    }

    [Fact]
    public async Task AnInvalidRequestIsAToolErrorThatSaysWhatIsWrong()
    {
        var result = await Call(ToolCall("start_crawl", $$"""{"url":"ftp://a.example/","conversationId":"{{Guid.NewGuid()}}"}"""));

        result.Body.Should().Contain("isError").And.Contain("only http and https");
    }

    [Fact]
    public async Task StartingCrawlsOverMcpTakesFromTheSameBucketAsTheRestEndpoint()
    {
        var conversation = Guid.NewGuid();
        for (var i = 0; i < 3; i++)
        {
            (await Call(ToolCall("start_crawl", $$"""{"url":"https://a.example/{{i}}","conversationId":"{{conversation}}"}"""))).Body
                .Should().NotContain("isError");
        }

        var limited = await Call(ToolCall("start_crawl", $$"""{"url":"https://a.example/new","conversationId":"{{conversation}}"}"""));

        limited.Body.Should().Contain("isError").And.Contain("Too many crawls started");
        _jobs.Keyed.Should().HaveCount(3);
    }

    [Fact]
    public async Task ContentIsReturnedAsMarkdownForACrawl()
    {
        var job = TestJobs.From(new CrawlSettings());
        _jobs.Add(job);
        _store.Put("obj-1", "<p>hi</p>");
        _pages.Stored.Add(new StoredPage(1, new StoredCopy("obj-1", new Uri("https://a.example/1"), PagePolicy.Default, "text/html", false), TestData.Now));

        var result = await Call(ToolCall("get_crawl_content", $$"""{"crawlId":"{{job.Token}}"}"""));

        result.Body.Should().Contain("Cleaned").And.Contain("hasMore");
    }
}
