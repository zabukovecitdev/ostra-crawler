using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Adapters.Postgres;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Postgres;

[Collection(PostgresDatabaseDefinition.Name)]
[Trait("Category", "Integration")]
public class PostgresFrontierScopeTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Hold = TimeSpan.FromSeconds(30);

    private readonly FakeTimeProvider _time = new(TestData.Now);

    public Task InitializeAsync() => postgres.Reset();

    public Task DisposeAsync() => Task.CompletedTask;

    private PostgresUrlFrontier Frontier() => new(postgres.DataSource, _time);

    private async Task<ClaimedUrl> ClaimOneOf(string url, string allowedHosts, RedirectScope redirectScope, bool isSeed = true)
    {
        var settings = new CrawlSettings { RedirectScope = redirectScope };
        var job = await PostgresTestData.InsertModeJob(postgres.DataSource, "site", allowedHosts, settings);
        var id = await PostgresTestData.InsertUrl(postgres.DataSource, job, url);
        await PostgresTestData.SetSeed(postgres.DataSource, id, isSeed);
        return (await Frontier().Claim(1, Lease, Hold, default)).Single();
    }

    private Task<string> AllowedHostsOf(int jobId) => PostgresTestData.Scalar<string>(
        postgres.DataSource, """SELECT "AllowedHosts" FROM "CrawlJobs" WHERE "Id" = @jobId""", new { jobId });

    private static FetchRecord Fetch() => new()
    {
        FetchedAt = TestData.Now,
        StatusCode = 301,
        ContentLength = 0,
        ResponseTimeMs = 42
    };

    [Theory]
    [InlineData(RedirectScope.SameHost)]
    [InlineData(RedirectScope.WwwVariant)]
    [InlineData(RedirectScope.AnyHost)]
    public async Task ClaimCarriesTheSettingsOfTheJob(RedirectScope scope)
    {
        var url = await ClaimOneOf("https://a.example/", """["a.example"]""", scope);

        url.Settings.Should().Be(new CrawlSettings { RedirectScope = scope });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClaimCarriesTheSeedMarkOfTheUrl(bool isSeed)
    {
        var url = await ClaimOneOf("https://a.example/", """["a.example"]""", RedirectScope.SameHost, isSeed);

        url.IsSeed.Should().Be(isSeed);
    }

    [Fact]
    public async Task AWwwVariantRedirectOfASeedAllowsTheWwwHost()
    {
        var url = await ClaimOneOf("https://c.example/", """["c.example"]""", RedirectScope.WwwVariant);

        await Frontier().Complete(url, new Redirected("https://www.c.example/").ToUpdate(url, TestData.Now), Fetch(), default);

        (await AllowedHostsOf(url.CrawlJobId)).Should().Contain("www.c.example");
    }
}
