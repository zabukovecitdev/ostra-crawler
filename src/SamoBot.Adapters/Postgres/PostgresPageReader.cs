using FluentResults;
using SamoBot.Core.Common;
using Dapper;
using Npgsql;
using SamoBot.Core.Directives;
using SamoBot.Core.Domain;
using SamoBot.Core.Ports;

namespace SamoBot.Adapters.Postgres;

public sealed class PostgresPageReader(NpgsqlDataSource dataSource) : IPageReader
{
    public async Task<PagedResult<PageSummary>> ListHostPages(string host, PageQuery query, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var parameters = new
        {
            Host = host,
            Pattern = LikePattern.Contains(query.Query),
            State = query.State.ToString().ToLowerInvariant(),
            query.Limit,
            query.Offset
        };
        var rows = await connection.QueryAsync<PageRow>(new CommandDefinition(PageSql.ListHostPages, parameters, cancellationToken: ct));
        var total = await connection.ExecuteScalarAsync<int>(new CommandDefinition(PageSql.CountHostPages, parameters, cancellationToken: ct));
        return new PagedResult<PageSummary>(total, rows.Select(row => row.ToSummary()).ToList());
    }

    public async Task<Result<PageDetail>> FindPage(int id, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var parameters = new { Id = id };
        var row = await connection.QuerySingleOrDefaultAsync<PageRow>(new CommandDefinition(PageSql.Find, parameters, cancellationToken: ct));
        if (row is null)
        {
            return Result.Fail<PageDetail>(new NotFoundError($"Page {id} was not found."));
        }

        var fetches = await connection.QueryAsync<PageFetch>(new CommandDefinition(PageSql.Fetches, parameters, cancellationToken: ct));
        var counts = await connection.QuerySingleAsync<LinkCounts>(new CommandDefinition(PageSql.LinkCounts, parameters, cancellationToken: ct));
        var foundOn = await connection.QuerySingleOrDefaultAsync<FoundOn>(new CommandDefinition(PageSql.FoundOn, parameters, cancellationToken: ct));
        return Result.Ok(row.ToDetail(fetches.ToList(), counts, foundOn));
    }

    public async Task<Result<PagedResult<PageLinkItem>>> ListLinks(int id, LinkQuery query, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var parameters = new { Id = id, query.Limit, query.Offset };
        if (!await connection.ExecuteScalarAsync<bool>(new CommandDefinition(PageSql.PageExists, parameters, cancellationToken: ct)))
        {
            return Result.Fail<PagedResult<PageLinkItem>>(new NotFoundError($"Page {id} was not found."));
        }

        var outgoing = query.Direction == LinkDirection.Out;
        var rows = await connection.QueryAsync<PageLinkItem>(
            new CommandDefinition(outgoing ? PageSql.OutgoingLinks : PageSql.IncomingLinks, parameters, cancellationToken: ct));
        var total = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(outgoing ? PageSql.CountOutgoingLinks : PageSql.CountIncomingLinks, parameters, cancellationToken: ct));
        return Result.Ok(new PagedResult<PageLinkItem>(total, rows.ToList()));
    }

    public async Task<Result<StoredCopy>> FindStoredCopy(int id, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<(string ObjectName, string Url, string? Policy, string? ContentType, bool CutAtCrawl)?>(
            new CommandDefinition(PageSql.StoredCopy, new { Id = id }, cancellationToken: ct));
        return row is { } found
            ? Result.Ok(new StoredCopy(found.ObjectName, new Uri(found.Url, UriKind.Absolute), PolicyOf(found.Policy), found.ContentType, found.CutAtCrawl))
            : Result.Fail<StoredCopy>(new NotFoundError($"Page {id} has no stored copy."));
    }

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
