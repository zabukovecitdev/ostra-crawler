using FluentMigrator;
using Ostra.Crawler.Migrations.Constants;

namespace Ostra.Crawler.Migrations.Migrations;

[Migration(20240101000034, "Add the conversation id and idempotency key to CrawlJobs")]
public class AddCrawlJobIdempotencyKey : Migration
{
    private const string KeyIndex = "UX_CrawlJobs_IdempotencyKey_Active";

    public override void Up()
    {
        Alter.Table(TableNames.Database.CrawlJobs)
            .AddColumn("ConversationId").AsGuid().Nullable()
            .AddColumn("IdempotencyKey").AsString().Nullable();

        Execute.Sql(
            $"""
            CREATE UNIQUE INDEX "{KeyIndex}" ON "{TableNames.Database.CrawlJobs}" ("IdempotencyKey")
            WHERE "IdempotencyKey" IS NOT NULL AND "Status" NOT IN ('Failed', 'Cancelled')
            """);
    }

    public override void Down()
    {
        Execute.Sql($"""DROP INDEX IF EXISTS "{KeyIndex}" """);
        Delete.Column("IdempotencyKey").FromTable(TableNames.Database.CrawlJobs);
        Delete.Column("ConversationId").FromTable(TableNames.Database.CrawlJobs);
    }
}
