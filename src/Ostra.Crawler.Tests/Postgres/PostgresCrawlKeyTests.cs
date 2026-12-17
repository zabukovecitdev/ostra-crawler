using FluentAssertions;
using Ostra.Crawler.Adapters.Postgres;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Postgres;

[Collection(PostgresDatabaseDefinition.Name)]
[Trait("Category", "Integration")]
public class PostgresCrawlKeyTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.Reset();

    public Task DisposeAsync() => Task.CompletedTask;

    private PostgresCrawlJobRepository Repository() => new(postgres.DataSource);

    private static CrawlJob NewJob() => CrawlJob.Create(TestJobs.Custom(null, ["https://a.example/"], 2, 100, false), TestData.Now).Value;

    [Fact]
    public async Task ConcurrentInsertsWithOneKeyYieldASingleWinner()
    {
        var key = CrawlKey.For(Guid.NewGuid(), "https://a.example/");

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Repository().InsertKeyed(NewJob(), key, 5, default)));

        results.Count(result => result.IsSuccess).Should().Be(1);
        results.Where(result => result.IsFailed).Should().AllSatisfy(result => result.Errors.Should().ContainSingle(error => error is DuplicateCrawlKeyError));
        (await Repository().FindActiveByKey(key, default)).IsSuccess.Should().BeTrue();
    }

    private static CrawlJob JobOf(string owner, string url) =>
        CrawlJob.Create(TestJobs.Custom(owner, [url], 2, 100, false), TestData.Now).Value;

    [Fact]
    public async Task ParallelStartsNeverExceedTheOwnersActiveCap()
    {
        var conversation = Guid.NewGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(i =>
            Repository().InsertKeyed(JobOf("agent-a", $"https://a.example/{i}"), CrawlKey.For(conversation, $"https://a.example/{i}"), 3, default)));

        results.Count(result => result.IsSuccess).Should().Be(3);
        results.Where(result => result.IsFailed).Should().AllSatisfy(result => result.Errors.Should().ContainSingle(error => error is TooManyRequestsError));
    }

    [Fact]
    public async Task AFinishedCrawlFreesItsSlotAndAnotherOwnerHasItsOwn()
    {
        var conversation = Guid.NewGuid();
        var first = (await Repository().InsertKeyed(JobOf("agent-a", "https://a.example/1"), CrawlKey.For(conversation, "https://a.example/1"), 1, default)).Value;
        var refused = await Repository().InsertKeyed(JobOf("agent-a", "https://a.example/2"), CrawlKey.For(conversation, "https://a.example/2"), 1, default);
        var other = await Repository().InsertKeyed(JobOf("agent-b", "https://a.example/2"), CrawlKey.For(conversation, "https://a.example/2b"), 1, default);
        await postgres.DataSource.CreateCommand($"""UPDATE "CrawlJobs" SET "Status" = 'Completed' WHERE "Id" = {first}""").ExecuteNonQueryAsync();
        var afterFinish = await Repository().InsertKeyed(JobOf("agent-a", "https://a.example/3"), CrawlKey.For(conversation, "https://a.example/3"), 1, default);

        (refused.IsFailed, other.IsSuccess, afterFinish.IsSuccess).Should().Be((true, true, true));
    }

    [Fact]
    public async Task ACancelledJobFreesTheKey()
    {
        var key = CrawlKey.For(Guid.NewGuid(), "https://a.example/");
        var id = (await Repository().InsertKeyed(NewJob(), key, 5, default)).Value;
        await postgres.DataSource.CreateCommand($"""UPDATE "CrawlJobs" SET "Status" = 'Cancelled' WHERE "Id" = {id}""").ExecuteNonQueryAsync();

        (await Repository().FindActiveByKey(key, default)).IsFailed.Should().BeTrue();
        (await Repository().InsertKeyed(NewJob(), key, 5, default)).IsSuccess.Should().BeTrue();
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
