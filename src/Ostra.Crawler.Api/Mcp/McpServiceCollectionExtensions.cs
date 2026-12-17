using Ostra.Crawler.Api.Crawls;

namespace Ostra.Crawler.Api.Mcp;

public static class McpServiceCollectionExtensions
{
    public const string Route = "/mcp";

    public static IServiceCollection AddOstraCrawlerCrawlTools(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<CrawlStarter>();
        services.AddScoped<CrawlProgressReader>();
        services
            .AddMcpServer()
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<CrawlTools>();
        return services;
    }

    public static IEndpointRouteBuilder MapOstraCrawlerMcp(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMcp(Route).RequireAuthorization();
        return endpoints;
    }
}
