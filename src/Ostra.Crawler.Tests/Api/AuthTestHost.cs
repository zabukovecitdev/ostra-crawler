using FluentAssertions;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ostra.Crawler.Api.Authentication;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Hosting;

namespace Ostra.Crawler.Tests.Api;

public sealed class AuthTestHost : IAsyncDisposable
{
    public const string ApiKey = "test-key";

    public const string PingPath = "/api/v1/test/ping";

    public const string RemoteHeader = "X-Test-Remote";

    private readonly WebApplication _app;

    private AuthTestHost(WebApplication app, IConfigurationRoot configuration)
    {
        _app = app;
        Configuration = configuration;
        Client = app.GetTestClient();
    }

    public HttpClient Client { get; }

    public IConfigurationRoot Configuration { get; }

    public static async Task<AuthTestHost> StartAsync(Dictionary<string, string?>? extraSettings = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(Settings());
        builder.Configuration.AddInMemoryCollection(extraSettings ?? new Dictionary<string, string?>());
        builder.Services.AddOstraCrawlerForwardedHeaders(builder.Configuration);
        builder.Services.AddOstraCrawlerRateLimiting(builder.Configuration);
        builder.Services.AddOstraCrawlerAuth(builder.Configuration);

        var app = builder.Build();
        app.Use((context, next) =>
        {
            if (context.Request.Headers.TryGetValue(RemoteHeader, out var peer))
            {
                context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(peer.ToString());
            }

            return next(context);
        });
        app.UseOstraCrawlerForwardedHeaders(builder.Configuration);
        app.UseOstraCrawlerAuthentication();
        app.UseOstraCrawlerRateLimiting();
        app.UseOstraCrawlerAuthorization();
        app.MapGet(PingPath, () => Results.NoContent()).RequireAuthorization();
        app.MapPost("/api/v1/test/crawl-start", (System.Security.Claims.ClaimsPrincipal user, CrawlStartLimiter limiter) =>
        {
            var admitted = limiter.TryAdmit(user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value);
            return admitted.IsSuccess ? Results.NoContent() : admitted.ToHttpResult();
        }).RequireAuthorization();
        await app.StartAsync();
        return new AuthTestHost(app, builder.Configuration);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }

    private static Dictionary<string, string?> Settings() => new()
    {
        ["DashboardApi:Key"] = ApiKey
    };
}
