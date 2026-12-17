using Microsoft.Extensions.Options;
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
        services.AddSingleton<CrawlWaiter>();
        services.AddScoped<PageFetcher>();
        services.AddOptions<FetchPageOptions>().BindConfiguration(FetchPageOptions.SectionName);
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<FetchPageOptions>>().Value);
        services
            .AddMcpServer()
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<FetchTools>()
            .WithTools<CrawlTools>();
        return services;
    }

    public static IEndpointRouteBuilder MapOstraCrawlerMcp(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMcp(Route).RequireAuthorization();
        return endpoints;
    }
}
