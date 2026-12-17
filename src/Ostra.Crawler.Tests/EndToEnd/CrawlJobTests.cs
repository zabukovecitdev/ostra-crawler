using FluentAssertions;
using Meilisearch;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Adapters;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Crawling;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Indexing;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Parsing;
using Ostra.Crawler.Core.Ports;
using Ostra.Crawler.Tests.Fakes;
using Ostra.Crawler.Tests.Postgres;
using CrawlProgress = Ostra.Crawler.Api.Crawls.CrawlProgress;

namespace Ostra.Crawler.Tests.EndToEnd;

[Collection(PostgresDatabaseDefinition.Name)]
[Trait("Category", "Integration")]
public class CrawlJobTests(PostgresFixture postgres, InfrastructureFixture infrastructure)
    : IClassFixture<InfrastructureFixture>, IAsyncLifetime
{
    private readonly FakeTimeProvider _time = new(TestData.Now);
    private readonly string _indexName = $"e2e_{Guid.NewGuid():N}";

    public Task InitializeAsync() => postgres.Reset();

    public Task DisposeAsync() => Task.CompletedTask;

    private ServiceProvider Build()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:ConnectionString"] = postgres.ConnectionString,
            ["Crawler:AllowPrivateAddresses"] = "true",
            ["MinIO:Endpoint"] = infrastructure.StorageHost,
            ["MinIO:Port"] = infrastructure.StoragePort.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["MinIO:AccessKey"] = InfrastructureFixture.StorageUser,
            ["MinIO:SecretKey"] = InfrastructureFixture.StorageUser,
            ["MinIO:BucketName"] = "e2e-content",
            ["Meilisearch:Host"] = infrastructure.MeilisearchUrl,
            ["Meilisearch:ApiKey"] = InfrastructureFixture.MeilisearchKey,
            ["Meilisearch:IndexName"] = _indexName
        }).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(_time)
            .AddOstraCrawlerCore()
            .AddOstraCrawlerAdapters(configuration)
            .BuildServiceProvider();
    }

    private static async Task<int> RunHandlersOnce(IServiceProvider root)
    {
        await using var scope = root.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var worked = await services.GetRequiredService<CrawlBatchHandler>().HandleBatch(default);
        worked += await services.GetRequiredService<ParseBatchHandler>().HandleBatch(default);
        worked += await services.GetRequiredService<IndexBatchHandler>().HandleBatch(default);
        await services.GetRequiredService<JobCompletionHandler>().HandleBatch(default);
        return worked;
    }

    private async Task RunUntilCompleted(ServiceProvider provider, int jobId)
    {
        var jobs = provider.GetRequiredService<ICrawlJobRepository>();
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < deadline)
        {
            var worked = await RunHandlersOnce(provider);
            if ((await jobs.Find(jobId, default)).Value.Status == CrawlJobStatus.Completed)
            {
                return;
            }

            _time.Advance(worked > 0 ? TimeSpan.FromMilliseconds(1100) : TimeSpan.FromSeconds(30));
        }

        throw new TimeoutException("The job did not complete within 60 seconds.");
    }

    private async Task<CrawlJob> CrawlPage(ServiceProvider provider, string url)
    {
        var jobs = provider.GetRequiredService<ICrawlJobRepository>();
        var request = new NewCrawlJob("agent-a", [url], false, CrawlJob.PageMode, CrawlSettings.SinglePage);
        var id = (await jobs.InsertKeyed(CrawlJob.Create(request, _time.GetUtcNow()).Value, PageKey.For(url, false), new KeyedInsertRules(5, _time.GetUtcNow().AddMinutes(-1)), default)).Value;
        await using (var scope = provider.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<CrawlJobService>().Start(id, default)).IsSuccess.Should().BeTrue();
        }

        await RunUntilCompleted(provider, id);
        return (await jobs.Find(id, default)).Value;
    }

    private async Task<(CrawlProgress Progress, CrawlJob? Reused)> ReadAsAnotherClient(ServiceProvider provider, CrawlJob job, string url)
    {
        await using var scope = provider.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<ICrawlJobRepository>();
        var progress = (await new CrawlProgressReader(jobs, scope.ServiceProvider.GetRequiredService<IJobLinkReader>()).Read(job.Token, default)).Value;
        var limits = new CrawlLimits();
        var now = _time.GetUtcNow();
        var window = new ReuseWindow(now - limits.FreshnessFor(null), now - limits.FailureFreshness, now - limits.StalePending);
        var reused = await jobs.FindReusable(PageKey.For(url, false), window, default);
        return (progress, reused.ValueOrDefault);
    }

    [Fact]
    public async Task AFetchedPageIsSettledReadableAndReusedByTheNextClientWithoutAnotherRequest()
    {
        await using var site = await StubSite.Start();
        await using var provider = Build();
        var url = $"{site.BaseUrl}/about";

        var job = await CrawlPage(provider, url);
        var (progress, reused) = await ReadAsAnotherClient(provider, job, url);
        await using var scope = provider.CreateAsyncScope();
        var content = (await scope.ServiceProvider.GetRequiredService<Ostra.Crawler.Core.Content.CrawlContentService>().Read(job.Token, 0, 1, default)).Value;

        CrawlReadiness.IsSettled(progress.Status, progress.PageLink).Should().BeTrue();
        CrawlStatusService.HasStoredPage(progress.PageLink).Should().BeTrue();
        content.Items.Should().ContainSingle().Which.Markdown.Should().Contain("About us.");
        reused!.Id.Should().Be(job.Id);
        site.Requested.Count(path => path == "/about").Should().Be(1);
    }

    [Fact]
    public async Task ARobotsDisallowedPageIsAFailedResultThatIsReusedForAWhileAndNeverRequested()
    {
        await using var site = await StubSite.Start();
        await using var provider = Build();
        var url = $"{site.BaseUrl}/private/secret";

        var job = await CrawlPage(provider, url);
        var (progress, reused) = await ReadAsAnotherClient(provider, job, url);

        (progress.Status.Word, progress.Status.Done).Should().Be((CrawlStatusService.Failed, true));
        progress.Status.Error.Should().Contain("robots.txt");
        reused!.Id.Should().Be(job.Id);
        site.Requested.Should().NotContain("/private/secret");
    }

    private Task<IReadOnlyList<T>> Rows<T>(string sql, object? parameters = null) =>
        PostgresTestData.Rows<T>(postgres.DataSource, sql, parameters);

    [Fact]
    public async Task CrawlingTheSeedsOfTheStubSiteFetchesOnlyThemAndFollowsTheRulesOfTheDesign()
    {
        await using var site = await StubSite.Start();
        await using var provider = Build();
        var service = provider.GetRequiredService<CrawlJobService>();
        var job = CrawlJob.Create(TestJobs.Custom(null, [$"{site.BaseUrl}/", $"{site.BaseUrl}/private/secret", $"{site.BaseUrl}/boom"], 0, null, false), _time.GetUtcNow()).Value;
        var jobId = await provider.GetRequiredService<ICrawlJobRepository>().Insert(job, default);
        (await service.Start(jobId, default)).IsSuccess.Should().BeTrue();

        await RunUntilCompleted(provider, jobId);

        var expected = new List<string> { $"{site.BaseUrl}/" };
        await AssertEachAllowedPageHasOneSuccessfulFetch(expected);
        await AssertTheDisallowedPageIsNeverFetched(site);
        await AssertTheFailingPageEndsDisabled(site);
        await AssertFetchesToTheHostAreAtLeastOneSecondApart();
        await AssertEveryFetchedPageIsInTheIndex(expected.Count);
    }

    private async Task AssertEachAllowedPageHasOneSuccessfulFetch(List<string> expected)
    {
        var fetches = await Rows<(string Url, long Count)>(
            """
            SELECT u."NormalizedUrl" AS "Url", count(*) AS "Count"
            FROM "UrlFetches" f JOIN "DiscoveredUrls" u ON u."Id" = f."DiscoveredUrlId"
            WHERE f."StatusCode" = 200 GROUP BY u."NormalizedUrl"
            """);

        fetches.Select(f => f.Url).Should().BeEquivalentTo(expected);
        fetches.Should().OnlyContain(f => f.Count == 1);
    }

    private async Task AssertTheDisallowedPageIsNeverFetched(StubSite site)
    {
        var row = await PostgresTestData.Row(
            postgres.DataSource, """SELECT * FROM "DiscoveredUrls" WHERE "NormalizedUrl" LIKE '%/private/secret'""");
        ((string)row.Status).Should().Be("Disabled");
        ((string)row.FailReason).Should().Be("robots");
        var fetches = await PostgresTestData.Scalar<long>(
            postgres.DataSource, """SELECT count(*) FROM "UrlFetches" WHERE "DiscoveredUrlId" = @id""", new { id = (int)row.Id });
        fetches.Should().Be(0);
        site.Requested.Should().NotContain("/private/secret");
    }

    private async Task AssertTheFailingPageEndsDisabled(StubSite site)
    {
        var row = await PostgresTestData.Row(
            postgres.DataSource, """SELECT * FROM "DiscoveredUrls" WHERE "NormalizedUrl" LIKE '%/boom'""");
        ((string)row.Status).Should().Be("Disabled");
        ((string)row.FailReason).Should().Be("max-failures");
        site.Requested.Count(path => path == "/boom").Should().Be(OutcomeClassifier.MaxFailures);
    }

    private async Task AssertFetchesToTheHostAreAtLeastOneSecondApart()
    {
        var times = await Rows<DateTime>("""SELECT "FetchedAt" FROM "UrlFetches" ORDER BY "FetchedAt" """);

        times.Zip(times.Skip(1), (earlier, later) => later - earlier)
            .Should().OnlyContain(gap => gap >= TimeSpan.FromSeconds(1));
    }

    private async Task AssertEveryFetchedPageIsInTheIndex(int pageCount)
    {
        var client = new MeilisearchClient(infrastructure.MeilisearchUrl, InfrastructureFixture.MeilisearchKey);
        var stats = await client.Index(_indexName).GetStatsAsync();
        stats.NumberOfDocuments.Should().Be(pageCount);

        await using var provider = Build();
        var hits = await provider.GetRequiredService<ISearchQuery>().Search("Home", 5, default);
        hits.Should().Contain(hit => hit.Title == "Home");
    }
}
