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
using Ostra.Crawler.Api.Crawls;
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
    private readonly FakeJobLinkReader _links = new();
    private readonly FakeTimeProvider _clock = new(TestData.Now);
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
        builder.Services.AddSingleton<IJobLinkReader>(_links);
        builder.Services.AddSingleton<IPageReader>(_pages);
        builder.Services.AddSingleton<IContentStore>(_store);
        builder.Services.AddSingleton<IMarkdownPipeline>(new FakeMarkdownPipeline());
        builder.Services.AddSingleton<TimeProvider>(_clock);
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

    private static System.Text.Json.JsonElement ToolResult(string body)
    {
        var data = body.Split('\n').First(line => line.StartsWith("data: ", StringComparison.Ordinal))["data: ".Length..];
        var text = System.Text.Json.JsonDocument.Parse(data).RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        return System.Text.Json.JsonDocument.Parse(text).RootElement;
    }

    private static string? Text(System.Text.Json.JsonElement result, string name) =>
        result.TryGetProperty(name, out var value) && value.ValueKind != System.Text.Json.JsonValueKind.Null ? value.ToString() : null;

    private static string IdIn(string body) =>
        System.Text.RegularExpressions.Regex.Match(body, "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}").Value;

    private CrawlJob FinishedPage(string url, LinkState state, PagePolicy? policy = null, string? failReason = null)
    {
        var job = TestJobs.From(CrawlSettings.SinglePage, CrawlJobStatus.Completed, CrawlJob.PageMode);
        _jobs.Add(job);
        _jobs.Keyed.Add(new KeyValuePair<string, CrawlJob>(PageKey.For(url, false).Hash, job));
        _links.Links.Add(new JobLinkFacts { Id = 1, Url = url, State = state, FailReason = failReason, StatusCode = failReason is null ? 200 : 404 });
        if (failReason is null)
        {
            _jobs.PageFetchedAt[job.Token] = TestData.Now;
            _store.Put("obj-1", "<p>hi</p>");
            _pages.Stored.Add(new StoredPage(1, new StoredCopy("obj-1", new Uri(url), policy ?? PagePolicy.Default, "text/html", false), TestData.Now));
        }

        return job;
    }

    [Fact]
    public async Task TheEndpointNeedsAnApiKeyAndListsFetchPageInsteadOfStartCrawl()
    {
        const string list = """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""";

        var anonymous = await Call(list, key: null);
        var listed = await Call(list);

        anonymous.Status.Should().Be(HttpStatusCode.Unauthorized);
        listed.Body.Should().Contain("fetch_page").And.Contain("get_crawl_status").And.Contain("get_crawl_content");
        listed.Body.Should().NotContain("start_crawl");
    }

    [Fact]
    public async Task WithoutWaitingItReturnsTheCrawlIdAtOnceAndASecondCallReusesTheCrawl()
    {
        const string arguments = """{"url":"https://a.example/","wait":false}""";

        var first = await Call(ToolCall(FetchTools.Name, arguments));
        var second = await Call(ToolCall(FetchTools.Name, arguments));
        var id = IdIn(first.Body);
        var status = await Call(ToolCall("get_crawl_status", $$"""{"crawlId":"{{id}}"}"""));

        id.Should().NotBeEmpty();
        (Text(ToolResult(first.Body), "done"), Text(ToolResult(first.Body), "cached"), Text(ToolResult(first.Body), "markdown")).Should().Be(("False", "False", null));
        (Text(ToolResult(second.Body), "crawlId"), Text(ToolResult(second.Body), "cached")).Should().Be((id, "True"));
        status.Body.Should().Contain("running");
        _jobs.Keyed.Should().ContainSingle();
    }

    [Fact]
    public async Task AnInvalidRequestIsAToolErrorThatSaysWhatIsWrong()
    {
        var result = await Call(ToolCall(FetchTools.Name, """{"url":"ftp://a.example/"}"""));

        result.Body.Should().Contain("isError").And.Contain("only http and https");
    }

    [Fact]
    public async Task StartingCrawlsOverMcpTakesFromTheSameBucketAsTheRestEndpoint()
    {
        for (var i = 0; i < 3; i++)
        {
            (await Call(ToolCall(FetchTools.Name, $$"""{"url":"https://a.example/{{i}}","wait":false}"""))).Body
                .Should().NotContain("isError");
        }

        var limited = await Call(ToolCall(FetchTools.Name, """{"url":"https://a.example/new","wait":false}"""));

        limited.Body.Should().Contain("isError").And.Contain("Too many crawls started");
        _jobs.Keyed.Should().HaveCount(3);
    }

    [Fact]
    public async Task AFreshCrawlOfThePageReturnsItsMarkdownAtOnce()
    {
        var job = FinishedPage("https://a.example/page", LinkState.Indexed);

        var result = await Call(ToolCall(FetchTools.Name, """{"url":"https://a.example/page"}"""));

        var page = ToolResult(result.Body);
        (Text(page, "crawlId"), Text(page, "markdown"), Text(page, "cached"), Text(page, "done")).Should().Be((job.Token.ToString(), "# Cleaned\n", "True", "True"));
        (Text(page, "nextOffset"), Text(page, "totalChars")).Should().Be((null, "10"));
    }

    [Fact]
    public async Task AFailedCrawlIsAResultWithItsErrorNotAToolError()
    {
        FinishedPage("https://a.example/missing", LinkState.Failed, failReason: "http-404");

        var result = await Call(ToolCall(FetchTools.Name, """{"url":"https://a.example/missing"}"""));

        var page = ToolResult(result.Body);
        (Text(page, "status"), Text(page, "error"), Text(page, "markdown")).Should().Be(("failed", "HTTP 404", null));
        result.Body.Should().NotContain("\"isError\":true");
    }

    [Fact]
    public async Task ANoarchivePageReturnsASkippedReasonInsteadOfMarkdown()
    {
        FinishedPage("https://a.example/private", LinkState.Indexed, new PagePolicy { Archive = false });

        var result = await Call(ToolCall(FetchTools.Name, """{"url":"https://a.example/private"}"""));

        var page = ToolResult(result.Body);
        Text(page, "skippedReason").Should().Contain("noarchive");
        Text(page, "markdown").Should().BeNull();
    }

    [Fact]
    public async Task ACrawlThatIsNotReadyInTimeReturnsDoneFalseAfterTheWait()
    {
        var waiting = Call(ToolCall(FetchTools.Name, """{"url":"https://a.example/slow","waitSeconds":2}"""));
        while (!waiting.IsCompleted)
        {
            await Task.Delay(5);
            _clock.Advance(TimeSpan.FromMilliseconds(250));
        }

        var result = await waiting;

        var page = ToolResult(result.Body);
        (Text(page, "status"), Text(page, "done"), Text(page, "markdown")).Should().Be(("running", "False", null));
        _clock.GetUtcNow().Should().BeOnOrAfter(TestData.Now.AddSeconds(2));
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
