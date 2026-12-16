using FluentMigrator;
using Ostra.Crawler.Migrations.Constants;

namespace Ostra.Crawler.Migrations.Migrations;

[Migration(20240101000033, "Add a lease to ParsedDocuments so several workers can claim index work")]
public class AddParsedDocumentsIndexLease : Migration
{
    public override void Up() => Alter.Table(TableNames.Database.ParsedDocuments)
        .AddColumn("IndexLeaseUntil").AsDateTimeOffset().Nullable();

    public override void Down() => Delete.Column("IndexLeaseUntil").FromTable(TableNames.Database.ParsedDocuments);
}
