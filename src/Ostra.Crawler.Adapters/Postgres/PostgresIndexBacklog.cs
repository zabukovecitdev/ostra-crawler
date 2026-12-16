using Dapper;
using Npgsql;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Postgres;

public sealed class PostgresIndexBacklog(NpgsqlDataSource dataSource, TimeProvider timeProvider) : IIndexBacklog
{
    private const string ClaimSql = $"""
        WITH picked AS (
            SELECT d."Id"
            FROM "{TableNames.ParsedDocuments}" d
            WHERE d."IndexedAt" IS NULL AND (d."IndexLeaseUntil" IS NULL OR d."IndexLeaseUntil" < @Now)
            ORDER BY d."Id"
            LIMIT @BatchSize
            FOR UPDATE SKIP LOCKED
        ),
        leased AS (
            UPDATE "{TableNames.ParsedDocuments}" d
            SET "IndexLeaseUntil" = @Now + make_interval(secs => @LeaseSeconds)
            FROM picked p WHERE p."Id" = d."Id"
            RETURNING d."Id", d."UrlFetchId", d."Title", d."Description", d."Keywords", d."Author", d."Language",
                      d."Canonical", d."BodyText", d."Policy"
        )
        SELECT d."Id" AS "PageId", d."UrlFetchId", u."Id" AS "DiscoveredUrlId", u."Host", u."Url", f."FetchedAt",
               COALESCE(d."Title", '') AS "Title", COALESCE(d."Description", '') AS "Description",
               COALESCE(d."Keywords", '') AS "Keywords", COALESCE(d."Author", '') AS "Author",
               COALESCE(d."Language", '') AS "Language", COALESCE(d."Canonical", '') AS "Canonical",
               COALESCE(d."BodyText", '') AS "BodyText", d."Policy"
        FROM leased d
        JOIN "{TableNames.UrlFetches}" f ON f."Id" = d."UrlFetchId"
        JOIN "{TableNames.DiscoveredUrls}" u ON u."Id" = f."DiscoveredUrlId"
        ORDER BY d."Id"
        """;

    private const string MarkSql = $"""
        UPDATE "{TableNames.ParsedDocuments}" SET "IndexedAt" = @Now, "IndexLeaseUntil" = NULL WHERE "Id" = ANY(@PageIds)
        """;

    static PostgresIndexBacklog() => DapperTypeHandlers.Register();

    public async Task<IReadOnlyList<PageToIndex>> Claim(int batchSize, TimeSpan lease, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var pages = await connection.QueryAsync<PageToIndex>(new CommandDefinition(ClaimSql, new { BatchSize = batchSize, Now = timeProvider.GetUtcNow(), LeaseSeconds = lease.TotalSeconds }, cancellationToken: ct));
        return pages.ToList();
    }

    public async Task MarkIndexed(IReadOnlyList<int> pageIds, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var parameters = new { PageIds = pageIds.ToArray(), Now = timeProvider.GetUtcNow() };
        await connection.ExecuteAsync(new CommandDefinition(MarkSql, parameters, cancellationToken: ct));
    }
}
