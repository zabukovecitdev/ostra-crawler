using FluentMigrator;

namespace Ostra.Crawler.Migrations.Migrations;

[Migration(20240101000035, "Drop the sitemap tables: a crawl fetches only the URL it is asked for")]
public class DropSitemapTables : Migration
{
    private static readonly string[] Tables = ["JobSeedHosts", "SitemapUrls", "SitemapFiles", "SitemapRequests"];

    public override void Up()
    {
        foreach (var table in Tables)
        {
            Execute.Sql($"""DROP TABLE IF EXISTS "{table}" """);
        }
    }

    public override void Down() =>
        throw new NotSupportedException(
            "Migration 035 dropped the sitemap tables and their rows. Restore a database backup taken before it to go back.");
}
