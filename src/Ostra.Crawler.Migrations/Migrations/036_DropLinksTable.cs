using FluentMigrator;

namespace Ostra.Crawler.Migrations.Migrations;

[Migration(20240101000036, "Drop the Links table: pages no longer record their outgoing links")]
public class DropLinksTable : Migration
{
    public override void Up() => Execute.Sql("""DROP TABLE IF EXISTS "Links" """);

    public override void Down() =>
        throw new NotSupportedException(
            "Migration 036 dropped the Links table and its rows. Restore a database backup taken before it to go back.");
}
