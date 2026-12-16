using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SamoBot.Core.Content;
using SamoBot.Core.Crawling;
using SamoBot.Core.Directives;
using SamoBot.Core.Indexing;
using SamoBot.Core.Jobs;
using SamoBot.Core.Parsing;

namespace SamoBot.Core;

public static class CoreServiceCollectionExtensions
{
    public static IServiceCollection AddSamoBotCore(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddMemoryCache();

        return services
            .AddCrawlDirectives()
            .AddCrawling()
            .AddParsing()
            .AddIndexing()
            .AddContent()
            .AddJobs();
    }

    private static IServiceCollection AddContent(this IServiceCollection services) => services
        .AddScoped<IMarkdownPipeline, MarkdownPipeline>()
        .AddScoped<CrawlContentService>();

    private static IServiceCollection AddCrawling(this IServiceCollection services) => services
        .AddScoped<RobotsGate>()
        .AddScoped<FetcherResolver>()
        .AddScoped<FetchRecorder>()
        .AddScoped<CrawlUrlHandler>()
        .AddScoped<CrawlBatchHandler>();

    private static IServiceCollection AddParsing(this IServiceCollection services) => services
        .AddScoped<ParsePageHandler>()
        .AddScoped<ParseBatchHandler>();

    private static IServiceCollection AddIndexing(this IServiceCollection services) => services
        .AddScoped<IndexBatchHandler>();

    private static IServiceCollection AddJobs(this IServiceCollection services) => services
        .AddScoped<CrawlJobService>()
        .AddScoped<JobCompletionHandler>();
}
