using Dapper;
using Npgsql;
using SamoBot.Core.Directives;
using SamoBot.Core.Domain;
using SamoBot.Core.Ports;

namespace SamoBot.Adapters.Postgres;

public sealed class PostgresPageReader(NpgsqlDataSource dataSource) : IPageReader
{
    public async Task<IReadOnlyList<StoredPage>> ListStoredPages(int crawlJobId, int afterPageId, int limit, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<(int PageId, string ObjectName, string Url, string? Policy, string? ContentType, bool CutAtCrawl, DateTime FetchedAt)>(
            new CommandDefinition(PageSql.StoredPages, new { JobId = crawlJobId, After = afterPageId, Limit = limit }, cancellationToken: ct));
        return rows
            .Select(row => new StoredPage(
                row.PageId,
                new StoredCopy(row.ObjectName, new Uri(row.Url, UriKind.Absolute), PolicyOf(row.Policy), row.ContentType, row.CutAtCrawl),
                new DateTimeOffset(DateTime.SpecifyKind(row.FetchedAt, DateTimeKind.Utc))))
            .ToList();
    }

    private static PagePolicy PolicyOf(string? json) => json is null ? PagePolicy.Default : PagePolicyJson.Read(json);
}
