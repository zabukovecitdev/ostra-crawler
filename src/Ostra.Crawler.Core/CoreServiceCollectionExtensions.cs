using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Crawling;
using Ostra.Crawler.Core.Directives;
using Ostra.Crawler.Core.Indexing;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Parsing;

namespace Ostra.Crawler.Core;

public static class CoreServiceCollectionExtensions
{
    public static IServiceCollection AddOstraCrawlerCore(this IServiceCollection services)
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
