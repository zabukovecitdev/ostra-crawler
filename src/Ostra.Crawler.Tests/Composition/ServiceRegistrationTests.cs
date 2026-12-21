using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ostra.Crawler.Adapters;
using Ostra.Crawler.Adapters.Markdown;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Crawling;
using Ostra.Crawler.Core.Indexing;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Parsing;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Composition;

public class ServiceRegistrationTests
{
    private static ServiceProvider Build()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = "Host=localhost;Database=none;Username=none;Password=none"
            })
            .Build();

        return new ServiceCollection()
            .AddLogging()
            .AddOstraCrawlerCore()
            .AddOstraCrawlerAdapters(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    [Theory]
    [InlineData(typeof(CrawlBatchHandler))]
    [InlineData(typeof(ParseBatchHandler))]
    [InlineData(typeof(IndexBatchHandler))]
    [InlineData(typeof(JobCompletionHandler))]
    [InlineData(typeof(CrawlJobService))]
    public async Task ResolveBuildsEachHandlerAndServiceWithAllItsDependencies(Type type)
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService(type).Should().NotBeNull();
        if (type != typeof(CrawlJobService))
        {
            scope.ServiceProvider.GetRequiredService(type).Should().BeAssignableTo<IWorkHandler>();
        }
    }

    [Fact]
    public async Task ResolveGivesExactlyOneSupportingFetcherForEveryUrl()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var fetchers = scope.ServiceProvider.GetServices<IFetcher>().ToList();

        fetchers.Should().HaveCount(2);
        foreach (var useJs in new[] { false, true })
        {
            var url = Fakes.TestData.Url(useJsRendering: useJs);
            fetchers.Count(fetcher => fetcher.Supports(url)).Should().Be(1);
        }
    }

    [Fact]
    public async Task ResolveBuildsTheMarkdownConverter()
    {
        await using var provider = Build();

        provider.GetRequiredService<IMarkdownConverter>().Should().BeOfType<ReverseMarkdownConverter>();
    }

    [Fact]
    public async Task ResolveBuildsTheMarkdownPipeline()
    {
        await using var provider = Build();

        await using var scope = provider.CreateAsyncScope();

        var pipeline = scope.ServiceProvider.GetRequiredService<IMarkdownPipeline>();
        pipeline.Should().BeOfType<MarkdownPipeline>();
        provider.GetRequiredService<IContentCleaner>().Should().BeOfType<AgentGuardContentCleaner>();

        var cleaned = await provider.GetRequiredService<IContentCleaner>()
            .Clean("Hello\u200B", new Uri("https://example.com/"), default);
        cleaned.IsSuccess.Should().BeTrue();
        cleaned.Value.Should().Be("Hello");
    }

    [Fact]
    public async Task ResolveReusesTheSameMeilisearchIndexForReadingAndWriting()
    {
        await using var provider = Build();

        provider.GetRequiredService<ISearchIndex>().Should().BeSameAs(provider.GetRequiredService<ISearchQuery>());
        provider.GetRequiredService<ILoggerFactory>().Should().NotBeNull();
    }

    [Fact]
    public async Task ResolveBuildsTheFetcherResolverThatTheCrawlerUses()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();

        var resolver = scope.ServiceProvider.GetRequiredService<FetcherResolver>();

        resolver.For(Fakes.TestData.Url()).Should().NotBeNull();
    }
}
