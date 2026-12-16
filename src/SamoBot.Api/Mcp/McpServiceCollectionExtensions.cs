using SamoBot.Api.Crawls;

namespace SamoBot.Api.Mcp;

public static class McpServiceCollectionExtensions
{
    public const string Route = "/mcp";

    public static IServiceCollection AddSamoBotCrawlTools(this IServiceCollection services)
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

    public static IEndpointRouteBuilder MapSamoBotMcp(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMcp(Route).RequireAuthorization();
        return endpoints;
    }
}
