using FluentMigrator;
using Ostra.Crawler.Migrations.Constants;

namespace Ostra.Crawler.Migrations.Migrations;

[Migration(20240101000027, "Remove the switch that turned robots.txt off")]
public class DropRespectRobots : Migration
{
    private const string Column = "RespectRobots";

    public override void Up()
    {
        Delete.Column(Column).FromTable(TableNames.Database.DiscoveredUrls);
        Delete.Column(Column).FromTable(TableNames.Database.CrawlJobs);
    }

    public override void Down()
    {
        Alter.Table(TableNames.Database.CrawlJobs).AddColumn(Column).AsBoolean().NotNullable().WithDefaultValue(true);
        Alter.Table(TableNames.Database.DiscoveredUrls).AddColumn(Column).AsBoolean().NotNullable().WithDefaultValue(true);
    }
}
