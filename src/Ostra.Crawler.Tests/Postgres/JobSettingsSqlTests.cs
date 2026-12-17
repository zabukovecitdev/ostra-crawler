using FluentAssertions;
using Ostra.Crawler.Adapters.Postgres;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Tests.Postgres;

[Collection(PostgresDatabaseDefinition.Name)]
[Trait("Category", "Integration")]
public class JobSettingsSqlTests(PostgresFixture postgres)
{
    private Task<T> ReadFromEmptySettings<T>(string expression) =>
        PostgresTestData.Scalar<T>(postgres.DataSource, $$"""SELECT {{expression}} FROM (SELECT '{}'::jsonb AS "Settings") j""");

    [Fact]
    public async Task ASettingMissingFromTheJsonReadsAsTheDefaultOfCrawlSettings()
    {
        var defaults = new CrawlSettings();

        (await ReadFromEmptySettings<int?>(JobSettingsSql.MaxUrls)).Should().Be(defaults.MaxUrls);
        (await ReadFromEmptySettings<bool>(JobSettingsSql.FollowExternalLinks)).Should().Be(defaults.FollowExternalLinks);
    }
}
