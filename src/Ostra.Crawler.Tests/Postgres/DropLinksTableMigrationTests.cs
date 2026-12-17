using FluentAssertions;

namespace Ostra.Crawler.Tests.Postgres;

[Collection(PostgresDatabaseDefinition.Name)]
[Trait("Category", "Integration")]
public sealed class DropLinksTableMigrationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const long Before = 20240101000035;
    private const long After = 20240101000036;

    private ScratchDatabase _scratch = null!;

    public async Task InitializeAsync()
    {
        _scratch = await ScratchDatabase.Create(postgres);
        _scratch.MigrateUp(Before);
    }

    public async Task DisposeAsync() => await _scratch.DisposeAsync();

    private Task<int> Tables() => PostgresTestData.Scalar<int>(
        _scratch.Data,
        """SELECT count(*)::int FROM information_schema.tables WHERE table_name IN ('Links')""");

    [Fact]
    public async Task UpDropsTheLinksTableAndKeepsTheCrawlTables()
    {
        (await Tables()).Should().Be(1);

        _scratch.MigrateUp(After);

        (await Tables()).Should().Be(0);
        var kept = await PostgresTestData.Scalar<int>(
            _scratch.Data, """SELECT count(*)::int FROM information_schema.tables WHERE table_name IN ('CrawlJobs', 'DiscoveredUrls', 'Hosts', 'RobotsTxt')""");
        kept.Should().Be(4);
    }
}
