using FluentMigrator;
using Ostra.Crawler.Migrations.Constants;

namespace Ostra.Crawler.Migrations.Migrations;

[Migration(20240101000037, "Deduplicate crawls by page instead of by conversation")]
public class ReplaceConversationKeyWithPageKey : Migration
{
    public const string InFlightIndex = "UX_CrawlJobs_PageKey_InFlight";

    public const string FreshnessIndex = "IX_CrawlJobs_PageKey_CompletedAt";

    public override void Up()
    {
        Alter.Table(TableNames.Database.CrawlJobs).AddColumn("PageKey").AsFixedLengthString(64).Nullable();
        Execute.Sql(
            $"""
            CREATE UNIQUE INDEX "{InFlightIndex}" ON "{TableNames.Database.CrawlJobs}" ("PageKey")
            WHERE "PageKey" IS NOT NULL AND "Status" IN ('Pending', 'Running', 'Paused')
            """);
        Execute.Sql(
            $"""
            CREATE INDEX "{FreshnessIndex}" ON "{TableNames.Database.CrawlJobs}" ("PageKey", "CompletedAt" DESC)
            WHERE "PageKey" IS NOT NULL
            """);
    }

    public override void Down()
    {
        Execute.Sql($"""DROP INDEX IF EXISTS "{FreshnessIndex}" """);
        Execute.Sql($"""DROP INDEX IF EXISTS "{InFlightIndex}" """);
        Delete.Column("PageKey").FromTable(TableNames.Database.CrawlJobs);
    }
}
