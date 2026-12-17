using FluentAssertions;
using Ostra.Crawler.Adapters.Postgres;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Postgres;

[Collection(PostgresDatabaseDefinition.Name)]
[Trait("Category", "Integration")]
public class PostgresPageKeyTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.Reset();

    public Task DisposeAsync() => Task.CompletedTask;

    private PostgresCrawlJobRepository Repository() => new(postgres.DataSource);

    private static readonly DateTimeOffset LongAgo = TestData.Now.AddDays(-30);

    private static CrawlJob NewJob(string url = "https://a.example/", string? owner = null) =>
        CrawlJob.Create(TestJobs.Custom(owner, [url], 0, 1, false), TestData.Now).Value;

    private Task<FluentResults.Result<CrawlJob>> Reusable(PageKey key, DateTimeOffset? freshSince = null, DateTimeOffset? failureSince = null) =>
        Repository().FindReusable(key, new ReuseWindow(freshSince ?? LongAgo, failureSince ?? LongAgo, LongAgo), default);

    private static KeyedInsertRules Cap(int max) => new(max, LongAgo);

    private Task<int> SetStatus(int id, string status, DateTimeOffset? completedAt = null) =>
        PostgresTestData.Scalar<int>(
            postgres.DataSource,
            """UPDATE "CrawlJobs" SET "Status" = @status, "CompletedAt" = @completedAt WHERE "Id" = @id RETURNING "Id" """,
            new { id, status, completedAt = completedAt ?? TestData.Now });

    private async Task<int> SeedUrl(int jobId, string? failReason = null)
    {
        var url = await PostgresTestData.InsertUrl(postgres.DataSource, jobId, $"https://a.example/{jobId}");
        await PostgresTestData.Scalar<int>(
            postgres.DataSource,
            """UPDATE "DiscoveredUrls" SET "FailReason" = @failReason WHERE "Id" = @url RETURNING "Id" """,
            new { url, failReason });
        return url;
    }

    private Task<int> StorePage(int urlId, DateTimeOffset fetchedAt) =>
        PostgresTestData.Scalar<int>(
            postgres.DataSource,
            """
            WITH f AS (
                INSERT INTO "UrlFetches" ("DiscoveredUrlId", "FetchedAt", "StatusCode", "ContentType", "ObjectName")
                VALUES (@urlId, @fetchedAt, 200, 'text/html', 'obj') RETURNING "Id")
            UPDATE "DiscoveredUrls" SET "LastFetchId" = (SELECT "Id" FROM f) WHERE "Id" = @urlId RETURNING "Id"
            """,
            new { urlId, fetchedAt });

    [Fact]
    public async Task ConcurrentInsertsWithOneKeyYieldASingleWinner()
    {
        var key = PageKey.For("https://a.example/", false);

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Repository().InsertKeyed(NewJob(), key, Cap(5), default)));

        results.Count(result => result.IsSuccess).Should().Be(1);
        results.Where(result => result.IsFailed).Should().AllSatisfy(result => result.Errors.Should().ContainSingle(error => error is DuplicateCrawlKeyError));
        (await Reusable(key)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ParallelStartsNeverExceedTheOwnersActiveCap()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(i =>
            Repository().InsertKeyed(NewJob($"https://a.example/{i}", "agent-a"), PageKey.For($"https://a.example/{i}", false), Cap(3), default)));

        results.Count(result => result.IsSuccess).Should().Be(3);
        results.Where(result => result.IsFailed).Should().AllSatisfy(result => result.Errors.Should().ContainSingle(error => error is TooManyRequestsError));
    }

    [Fact]
    public async Task AFinishedCrawlFreesItsSlotAndAnotherOwnerHasItsOwn()
    {
        var first = (await Repository().InsertKeyed(NewJob("https://a.example/1", "agent-a"), PageKey.For("https://a.example/1", false), Cap(1), default)).Value;
        var refused = await Repository().InsertKeyed(NewJob("https://a.example/2", "agent-a"), PageKey.For("https://a.example/2", false), Cap(1), default);
        var other = await Repository().InsertKeyed(NewJob("https://a.example/2", "agent-b"), PageKey.For("https://a.example/2", false), Cap(1), default);
        await SetStatus(first, "Completed");
        var afterFinish = await Repository().InsertKeyed(NewJob("https://a.example/3", "agent-a"), PageKey.For("https://a.example/3", false), Cap(1), default);

        (refused.IsFailed, other.IsSuccess, afterFinish.IsSuccess).Should().Be((true, true, true));
    }

    [Fact]
    public async Task ACancelledJobIsNotReusedAndFreesTheKey()
    {
        var key = PageKey.For("https://a.example/", false);
        var id = (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).Value;
        await SetStatus(id, "Cancelled");

        (await Reusable(key)).IsFailed.Should().BeTrue();
        (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ACompletedCrawlNoLongerBlocksANewOne()
    {
        var key = PageKey.For("https://a.example/", false);
        var id = (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).Value;
        await SetStatus(id, "Completed");

        (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task AStoredPageIsReusedOnlyWhileItsFetchIsFresh()
    {
        var key = PageKey.For("https://a.example/", false);
        var id = (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).Value;
        await StorePage(await SeedUrl(id), TestData.Now.AddMinutes(-30));
        await SetStatus(id, "Completed", TestData.Now.AddMinutes(-29));

        var fresh = await Reusable(key, freshSince: TestData.Now.AddHours(-1), failureSince: TestData.Now);
        var stale = await Reusable(key, freshSince: TestData.Now.AddMinutes(-10), failureSince: TestData.Now);

        fresh.Value.Id.Should().Be(id);
        stale.IsFailed.Should().BeTrue();
    }

    [Fact]
    public async Task AHardFailureIsReusedWithinItsWindowAndATransientOneNever()
    {
        var hardKey = PageKey.For("https://a.example/missing", false);
        var transientKey = PageKey.For("https://a.example/slow", false);
        var hard = (await Repository().InsertKeyed(NewJob("https://a.example/missing"), hardKey, Cap(5), default)).Value;
        var transient = (await Repository().InsertKeyed(NewJob("https://a.example/slow"), transientKey, Cap(5), default)).Value;
        await SeedUrl(hard, "http-404");
        await SeedUrl(transient, "max-failures");
        await SetStatus(hard, "Completed", TestData.Now.AddMinutes(-2));
        await SetStatus(transient, "Completed", TestData.Now.AddMinutes(-2));

        (await Reusable(hardKey, failureSince: TestData.Now.AddMinutes(-5))).Value.Id.Should().Be(hard);
        (await Reusable(hardKey, failureSince: TestData.Now.AddMinutes(-1))).IsFailed.Should().BeTrue();
        (await Reusable(transientKey, failureSince: TestData.Now.AddMinutes(-5))).IsFailed.Should().BeTrue();
    }

    [Fact]
    public async Task AFreshPageIsPreferredToANewerHardFailure()
    {
        var key = PageKey.For("https://a.example/", false);
        var page = (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).Value;
        await StorePage(await SeedUrl(page), TestData.Now.AddMinutes(-10));
        await SetStatus(page, "Completed", TestData.Now.AddMinutes(-10));
        var failed = (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).Value;
        await SeedUrl(failed, "http-404");
        await SetStatus(failed, "Completed", TestData.Now.AddMinutes(-1));

        (await Reusable(key)).Value.Id.Should().Be(page);
    }

    [Fact]
    public async Task AStalePendingCrawlIsNotReusedAndTheNextInsertCancelsIt()
    {
        var key = PageKey.For("https://a.example/", false);
        var stale = (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).Value;

        var reused = await Repository().FindReusable(key, new ReuseWindow(LongAgo, LongAgo, TestData.Now.AddSeconds(1)), default);
        var next = await Repository().InsertKeyed(NewJob(), key, new KeyedInsertRules(5, TestData.Now.AddSeconds(1)), default);

        reused.IsFailed.Should().BeTrue();
        next.IsSuccess.Should().BeTrue();
        (await Repository().Find(stale, default)).Value.Status.Should().Be(CrawlJobStatus.Cancelled);
    }

    [Fact]
    public async Task ACrawlInFlightIsPreferredOverAFinishedOne()
    {
        var key = PageKey.For("https://a.example/", false);
        var done = (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).Value;
        await StorePage(await SeedUrl(done), TestData.Now);
        await SetStatus(done, "Completed");
        var running = (await Repository().InsertKeyed(NewJob(), key, Cap(5), default)).Value;

        (await Reusable(key)).Value.Id.Should().Be(running);
    }

    [Fact]
    public async Task StoredPagesListsTheLatestFetchPerUrlAfterTheCursorInOrder()
    {
        var jobId = await PostgresTestData.InsertJob(postgres.DataSource);
        var first = await PostgresTestData.InsertUrl(postgres.DataSource, jobId, "https://a.example/1");
        var second = await PostgresTestData.InsertUrl(postgres.DataSource, jobId, "https://a.example/2");
        await PostgresTestData.InsertUrl(postgres.DataSource, jobId, "https://a.example/never-fetched");
        await PostgresTestData.InsertFetch(postgres.DataSource, first, "old");
        await PostgresTestData.InsertFetch(postgres.DataSource, first, "new");
        await PostgresTestData.InsertFetch(postgres.DataSource, second, "two");
        var reader = new PostgresPageReader(postgres.DataSource);

        var all = await reader.ListStoredPages(jobId, 0, 10, default);
        var after = await reader.ListStoredPages(jobId, first, 10, default);

        all.Select(page => (page.PageId, page.Copy.ObjectName)).Should().Equal((first, "new"), (second, "two"));
        after.Select(page => page.PageId).Should().Equal(second);
    }

    [Fact]
    public async Task StoredPagesSayWhetherTheLatestFetchIsParsed()
    {
        var jobId = await PostgresTestData.InsertJob(postgres.DataSource);
        var parsedUrl = await PostgresTestData.InsertUrl(postgres.DataSource, jobId, "https://a.example/1");
        var pendingUrl = await PostgresTestData.InsertUrl(postgres.DataSource, jobId, "https://a.example/2");
        var fetch = await PostgresTestData.InsertFetch(postgres.DataSource, parsedUrl, "one");
        await PostgresTestData.InsertFetch(postgres.DataSource, pendingUrl, "two");
        await PostgresTestData.Scalar<int>(
            postgres.DataSource,
            """INSERT INTO "ParsedDocuments" ("UrlFetchId", "Title", "Policy") VALUES (@fetch, 't', '{}') RETURNING "Id" """,
            new { fetch });

        var pages = await new PostgresPageReader(postgres.DataSource).ListStoredPages(jobId, 0, 10, default);

        pages.Select(page => (page.PageId, page.Parsed)).Should().Equal((parsedUrl, true), (pendingUrl, false));
    }
}
