using Microsoft.AspNetCore.RateLimiting;
using Ostra.Crawler.Api.Hosting;

namespace Ostra.Crawler.Api.Crawls;

public static class CrawlEndpoints
{
    public static IEndpointRouteBuilder MapCrawlEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var crawls = endpoints.MapGroup(CrawlRoutes.Base).RequireAuthorization().WithTags("Crawls");

        crawls.MapPost("", CrawlHandlers.Start).RequireRateLimiting(RateLimitingExtensions.CrawlStartPolicy);
        crawls.MapGet("/{token:guid}", CrawlHandlers.Status);
        crawls.MapGet("/{token:guid}/content", CrawlHandlers.Content);
        crawls.MapDelete("/{token:guid}", CrawlHandlers.Cancel);
        return endpoints;
    }
}
