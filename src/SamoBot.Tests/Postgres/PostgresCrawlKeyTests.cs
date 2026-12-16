using FluentAssertions;
using SamoBot.Adapters.Postgres;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;
using SamoBot.Tests.Fakes;

namespace SamoBot.Tests.Postgres;

[Collection(PostgresDatabaseDefinition.Name)]
[Trait("Category", "Integration")]
public class PostgresCrawlKeyTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.Reset();

    public Task DisposeAsync() => Task.CompletedTask;

    private PostgresCrawlJobRepository Repository() => new(postgres.DataSource);

    private static CrawlJob NewJob() => CrawlJob.Create(NewCrawlJob.Custom(null, ["https://a.example/"], 2, 100, false), TestData.Now).Value;

    [Fact]
    public async Task ConcurrentInsertsWithOneKeyYieldASingleWinner()
    {
        var key = CrawlKey.For(Guid.NewGuid(), "https://a.example/");

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Repository().InsertKeyed(NewJob(), key, default)));

        results.Count(result => result.IsSuccess).Should().Be(1);
        results.Where(result => result.IsFailed).Should().AllSatisfy(result => result.Errors.Should().ContainSingle(error => error is DuplicateCrawlKeyError));
        (await Repository().FindActiveByKey(key, default)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ACancelledJobFreesTheKey()
    {
        var key = CrawlKey.For(Guid.NewGuid(), "https://a.example/");
        var id = (await Repository().InsertKeyed(NewJob(), key, default)).Value;
        await postgres.DataSource.CreateCommand($"""UPDATE "CrawlJobs" SET "Status" = 'Cancelled' WHERE "Id" = {id}""").ExecuteNonQueryAsync();

        (await Repository().FindActiveByKey(key, default)).IsFailed.Should().BeTrue();
        (await Repository().InsertKeyed(NewJob(), key, default)).IsSuccess.Should().BeTrue();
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
}
