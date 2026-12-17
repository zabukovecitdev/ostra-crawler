using System.Net;
using FluentAssertions;
using Ostra.Crawler.Adapters.Postgres;
using Ostra.Crawler.Core.Ports;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Postgres;

[Collection(PostgresDatabaseDefinition.Name)]
[Trait("Category", "Integration")]
public class PostgresHostAddressCacheTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.Reset();

    public Task DisposeAsync() => Task.CompletedTask;

    private PostgresHostAddressCache Cache => new(postgres.DataSource);

    private static ResolvedHost Resolved(string host, params string[] addresses) =>
        new(host, addresses.Select(IPAddress.Parse).ToList(), TestData.Now);

    [Fact]
    public async Task FindOfAnUnknownHostReturnsNull() =>
        (await Cache.Find("nobody.example", default)).IsFailed.Should().BeTrue();

    [Fact]
    public async Task SaveThenFindRoundTripsTheAddressesAndTheTime()
    {
        var job = await PostgresTestData.InsertJob(postgres.DataSource);
        await PostgresTestData.InsertUrl(postgres.DataSource, job, "https://a.example/");

        await Cache.Save(Resolved("a.example", "8.8.8.8", "2606:4700:4700::1111"), default);
        var found = (await Cache.Find("a.example", default)).Value;

        found.Addresses.Select(a => a.ToString()).Should().Equal("8.8.8.8", "2606:4700:4700::1111");
        found.ResolvedAt.Should().Be(TestData.Now);
    }

    [Fact]
    public async Task SaveAlsoCoversTheHostRowWithAPort()
    {
        var job = await PostgresTestData.InsertJob(postgres.DataSource);
        await PostgresTestData.InsertUrl(postgres.DataSource, job, "https://a.example:8443/");

        await Cache.Save(Resolved("a.example", "8.8.8.8"), default);

        (await Cache.Find("a.example", default)).Value.Addresses.Should().ContainSingle();
    }

    [Fact]
    public async Task ClearForgetsTheAddresses()
    {
        var job = await PostgresTestData.InsertJob(postgres.DataSource);
        await PostgresTestData.InsertUrl(postgres.DataSource, job, "https://a.example/");
        await Cache.Save(Resolved("a.example", "8.8.8.8"), default);

        await Cache.Clear("a.example", default);

        (await Cache.Find("a.example", default)).IsFailed.Should().BeTrue();
    }

    [Fact]
    public async Task AnUnderscoreInAHostNameIsNotAWildcard()
    {
        foreach (var host in new[] { "a_b.example", "axb.example:8080" })
        {
            await PostgresTestData.Scalar<int>(
                postgres.DataSource,
                """INSERT INTO "Hosts" ("Host", "NextAllowedAt") VALUES (@host, @due) RETURNING 1""",
                new { host, due = TestData.Now });
        }

        await Cache.Save(Resolved("a_b.example", "8.8.8.8"), default);

        (await Cache.Find("a_b.example", default)).Value.Addresses.Should().ContainSingle();
        var other = await PostgresTestData.Scalar<int>(
            postgres.DataSource,
            """SELECT count(*)::int FROM "Hosts" WHERE "Host" = 'axb.example:8080' AND "ResolvedAt" IS NOT NULL""");
        other.Should().Be(0);
        (await Cache.Find("axb.example", default)).IsFailed.Should().BeTrue();
    }

    [Fact]
    public async Task SaveForAHostWithoutARowStoresNothingAndDoesNotThrow()
    {
        await Cache.Save(Resolved("ghost.example", "8.8.8.8"), default);

        (await Cache.Find("ghost.example", default)).IsFailed.Should().BeTrue();
    }
}
