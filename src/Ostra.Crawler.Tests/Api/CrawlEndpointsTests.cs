using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ostra.Crawler.Api.Authentication;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Api.Hosting;
using FluentResults;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Ports;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Api;

public sealed class CrawlEndpointsTests : IAsyncLifetime
{
    private const string Key = "test-key";

    private readonly FakeCrawlJobRepository _jobs = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["DashboardApi:Key"] = Key });
        builder.Services.AddScoped<CrawlJobService>();
        builder.Services.AddScoped<CrawlStarter>();
        builder.Services.AddScoped<CrawlProgressReader>();
        builder.Services.AddScoped<CrawlContentService>();
        builder.Services.AddSingleton<IMarkdownPipeline>(new NoMarkdownPipeline());
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddOstraCrawlerAuth(builder.Configuration);
        builder.Services.AddOstraCrawlerRateLimiting(builder.Configuration);
        builder.Services.AddSingleton<ICrawlJobRepository>(_jobs);
        builder.Services.AddSingleton<IUrlFrontier>(new FakeUrlFrontier());
        builder.Services.AddSingleton<ICrawlEventPublisher>(new FakeEventPublisher());
        builder.Services.AddSingleton<IJobLinkReader>(new FakeJobLinkReader());
        builder.Services.AddSingleton<IPageReader>(new FakePageReader());
        builder.Services.AddSingleton<IContentStore>(new FakeContentStore());
        builder.Services.AddSingleton<CrawlLimits>(new CrawlLimits());
        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapCrawlEndpoints();
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    private static HttpRequestMessage Call(HttpMethod method, string path, bool withKey = true)
    {
        var request = new HttpRequestMessage(method, path);
        if (withKey)
        {
            request.Headers.Add("X-Api-Key", Key);
        }

        return request;
    }

    [Fact]
    public async Task EveryCrawlRouteNeedsTheApiKey()
    {
        var token = Guid.NewGuid();
        var calls = new[]
        {
            (HttpMethod.Post, "/api/v1/crawls"),
            (HttpMethod.Get, $"/api/v1/crawls/{token}"),
            (HttpMethod.Get, $"/api/v1/crawls/{token}/content"),
            (HttpMethod.Delete, $"/api/v1/crawls/{token}")
        };

        foreach (var (method, path) in calls)
        {
            (await _client.SendAsync(Call(method, path, withKey: false))).StatusCode.Should().Be(HttpStatusCode.Unauthorized, path);
        }
    }

    [Fact]
    public async Task StartingACrawlAnswers202WithTheStatusLocation()
    {
        var request = Call(HttpMethod.Post, "/api/v1/crawls");
        request.Content = JsonContent.Create(new { conversationId = Guid.NewGuid(), url = "https://a.example/" });

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        response.Headers.Location!.OriginalString.Should().Be(body.GetProperty("statusUrl").GetString());
        body.GetProperty("statusUrl").GetString().Should().Be($"/api/v1/crawls/{body.GetProperty("token").GetGuid()}");
    }

    [Fact]
    public async Task AnUnknownTokenIsA404ProblemOnEveryTokenRoute()
    {
        var token = Guid.NewGuid();
        var calls = new[]
        {
            (HttpMethod.Get, $"/api/v1/crawls/{token}"),
            (HttpMethod.Get, $"/api/v1/crawls/{token}/content"),
            (HttpMethod.Delete, $"/api/v1/crawls/{token}")
        };

        foreach (var (method, path) in calls)
        {
            var response = await _client.SendAsync(Call(method, path));
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, path);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        }
    }

    private sealed class NoMarkdownPipeline : IMarkdownPipeline
    {
        public Task<Result<string>> Render(FetchedDocument document, CancellationToken ct) => Task.FromResult(Result.Ok(string.Empty));
    }
}
