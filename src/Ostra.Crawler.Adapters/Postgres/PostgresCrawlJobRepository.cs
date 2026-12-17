using FluentResults;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Jobs;
using System.Text.Json;
using Dapper;
using Npgsql;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Postgres;

public sealed class PostgresCrawlJobRepository(NpgsqlDataSource dataSource) : ICrawlJobRepository
{
    private const string Columns = $"""
        j."Id", j."OwnerUserId", j."SeedUrls", j."AllowedHosts", j."UseJsRendering", j."Mode", j."Settings", j."Token",
        j."CreatedAt", j."Status", j."UpdatedAt", j."StartedAt", j."CompletedAt"
        """;

    private const string GetSql = $"""SELECT {Columns} FROM "{TableNames.CrawlJobs}" j WHERE j."Id" = @Id""";

    private const string GetByTokenSql = $"""SELECT {Columns} FROM "{TableNames.CrawlJobs}" j WHERE j."Token" = @Token""";

    private const string ListSql = $"""SELECT {Columns} FROM "{TableNames.CrawlJobs}" j ORDER BY j."Id" DESC LIMIT @Limit""";

    private const string InsertSql = $"""
        INSERT INTO "{TableNames.CrawlJobs}"
            ("OwnerUserId", "Status", "SeedUrls", "AllowedHosts", "UseJsRendering", "Mode", "Settings", "Token", "CreatedAt", "UpdatedAt")
        VALUES
            (@OwnerUserId, @Status, @SeedUrls, @AllowedHosts, @UseJsRendering, @Mode, @Settings::jsonb, @Token, @CreatedAt, @UpdatedAt)
        RETURNING "Id"
        """;

    private const string InFlight = "('Pending', 'Running', 'Paused')";

    private const string LiveInFlight = """
        (j."Status" IN ('Running', 'Paused') OR (j."Status" = 'Pending' AND j."CreatedAt" >= @PendingSince))
        """;

    private const string HasFreshPage = $"""
        (j."Status" = 'Completed' AND EXISTS (
            SELECT 1 FROM "{TableNames.DiscoveredUrls}" u
            JOIN "{TableNames.UrlFetches}" f ON f."Id" = u."LastFetchId"
            WHERE u."CrawlJobId" = j."Id" AND f."ObjectName" IS NOT NULL AND f."FetchedAt" >= @FreshSince))
        """;

    private const string IsRecentHardFailure = $"""
        (j."Status" = 'Completed' AND j."CompletedAt" >= @FailureFreshSince
         AND NOT EXISTS (
             SELECT 1 FROM "{TableNames.DiscoveredUrls}" u
             LEFT JOIN "{TableNames.UrlFetches}" f ON f."Id" = u."LastFetchId"
             WHERE u."CrawlJobId" = j."Id" AND (f."ObjectName" IS NOT NULL OR u."FailReason" = 'max-failures')))
        """;

    private const string FindReusableSql = $"""
        SELECT {Columns} FROM "{TableNames.CrawlJobs}" j
        WHERE j."PageKey" = @Key AND ({LiveInFlight} OR {HasFreshPage} OR {IsRecentHardFailure})
        ORDER BY {LiveInFlight} DESC, {HasFreshPage} DESC, j."CompletedAt" DESC NULLS LAST, j."Id" DESC
        LIMIT 1
        """;

    private const string CancelStalePendingSql = $"""
        UPDATE "{TableNames.CrawlJobs}" SET "Status" = 'Cancelled', "UpdatedAt" = now(), "CompletedAt" = now()
        WHERE "PageKey" = @Key AND "Status" = 'Pending' AND "CreatedAt" < @StalePendingBefore
        """;

    private const int ActiveCapRetryAfterSeconds = 60;

    private const string LockOwnerSql = "SELECT pg_advisory_xact_lock(hashtextextended(@Owner, 0))";

    private const string CountActiveSql = $"""
        SELECT count(*) FROM "{TableNames.CrawlJobs}" WHERE "OwnerUserId" = @Owner AND "Status" IN ('Pending', 'Running')
        """;

    private const string InsertKeyedSql = $"""
        INSERT INTO "{TableNames.CrawlJobs}"
            ("OwnerUserId", "Status", "SeedUrls", "AllowedHosts", "UseJsRendering", "Mode", "Settings", "Token", "CreatedAt", "UpdatedAt",
             "PageKey")
        VALUES
            (@OwnerUserId, @Status, @SeedUrls, @AllowedHosts, @UseJsRendering, @Mode, @Settings::jsonb, @Token, @CreatedAt, @UpdatedAt,
             @Key)
        ON CONFLICT ("PageKey") WHERE "PageKey" IS NOT NULL AND "Status" IN {InFlight} DO NOTHING
        RETURNING "Id"
        """;

    private const string SaveSql = $"""
        UPDATE "{TableNames.CrawlJobs}"
        SET "Status" = @Status, "UpdatedAt" = @UpdatedAt, "StartedAt" = @StartedAt, "CompletedAt" = @CompletedAt
        WHERE "Id" = @Id
        """;

    private const string CompleteSql = $"""
        UPDATE "{TableNames.CrawlJobs}" j
        SET "Status" = 'Completed', "CompletedAt" = @Now, "UpdatedAt" = @Now
        WHERE j."Status" = 'Running'
          AND NOT EXISTS (
              SELECT 1 FROM "{TableNames.DiscoveredUrls}" u
              WHERE u."CrawlJobId" = j."Id"
                AND (u."Status" = 'InFlight'
                     OR (u."Status" = 'Idle' AND (u."LastCrawlAt" IS NULL OR u."FailCount" > 0))))
          AND NOT EXISTS (
              SELECT 1 FROM "{TableNames.UrlFetches}" f
              JOIN "{TableNames.DiscoveredUrls}" u ON u."Id" = f."DiscoveredUrlId"
              WHERE u."CrawlJobId" = j."Id" AND f."ParsedAt" IS NULL AND f."ObjectName" IS NOT NULL)
        RETURNING j."Id"
        """;

    static PostgresCrawlJobRepository() => DapperTypeHandlers.Register();

    public async Task<Result<CrawlJob>> Find(int id, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var job = await connection.QuerySingleOrDefaultAsync<CrawlJob>(new CommandDefinition(GetSql, new { Id = id }, cancellationToken: ct));
        return job is null ? Result.Fail<CrawlJob>(new JobNotFoundError(id)) : Result.Ok(job);
    }

    public async Task<Result<CrawlJob>> FindByToken(Guid token, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var job = await connection.QuerySingleOrDefaultAsync<CrawlJob>(new CommandDefinition(GetByTokenSql, new { Token = token }, cancellationToken: ct));
        return job is null ? Result.Fail<CrawlJob>(new NotFoundError($"Crawl {token} was not found.")) : Result.Ok(job);
    }

    public async Task<IReadOnlyList<CrawlJob>> ListRecent(int limit, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var jobs = await connection.QueryAsync<CrawlJob>(new CommandDefinition(ListSql, new { Limit = limit }, cancellationToken: ct));
        return jobs.ToList();
    }

    public async Task<int> Insert(CrawlJob job, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(InsertSql, Parameters(job), cancellationToken: ct));
    }

    public async Task<Result<CrawlJob>> FindReusable(PageKey key, ReuseWindow window, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var parameters = new { Key = key.Hash, window.FreshSince, window.FailureFreshSince, window.PendingSince };
        var job = await connection.QuerySingleOrDefaultAsync<CrawlJob>(new CommandDefinition(FindReusableSql, parameters, cancellationToken: ct));
        return job is null ? Result.Fail<CrawlJob>(new NotFoundError("No reusable crawl of this page.")) : Result.Ok(job);
    }

    public async Task<Result<int>> InsertKeyed(CrawlJob job, PageKey key, KeyedInsertRules rules, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var stale = new { Key = key.Hash, rules.StalePendingBefore };
        await connection.ExecuteAsync(new CommandDefinition(CancelStalePendingSql, stale, transaction, cancellationToken: ct));
        if (job.OwnerUserId is { } owner)
        {
            await connection.ExecuteAsync(new CommandDefinition(LockOwnerSql, new { Owner = owner }, transaction, cancellationToken: ct));
            var active = await connection.ExecuteScalarAsync<int>(new CommandDefinition(CountActiveSql, new { Owner = owner }, transaction, cancellationToken: ct));
            if (active >= rules.MaxActivePerOwner)
            {
                return Result.Fail<int>(new TooManyRequestsError($"This client already has {active} crawls queued or running.", ActiveCapRetryAfterSeconds));
            }
        }

        var parameters = new DynamicParameters(Parameters(job));
        parameters.Add("Key", key.Hash);
        var id = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(InsertKeyedSql, parameters, transaction, cancellationToken: ct));
        await transaction.CommitAsync(ct);
        return id is { } inserted ? Result.Ok(inserted) : Result.Fail<int>(new DuplicateCrawlKeyError());
    }

    public async Task Save(CrawlJob job, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(SaveSql, Parameters(job), cancellationToken: ct));
    }

    public async Task<IReadOnlyList<int>> CompleteFinishedJobs(DateTimeOffset now, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var ids = await connection.QueryAsync<int>(new CommandDefinition(CompleteSql, new { Now = now }, cancellationToken: ct));
        return ids.ToList();
    }

    private static object Parameters(CrawlJob job) => new
    {
        job.Id,
        job.OwnerUserId,
        Status = job.Status.ToString(),
        SeedUrls = JsonSerializer.Serialize(job.SeedUrls, JsonDefaults.Options),
        AllowedHosts = JsonSerializer.Serialize(job.AllowedHosts, JsonDefaults.Options),
        job.UseJsRendering,
        job.Mode,
        Settings = JsonSerializer.Serialize(job.Settings, JsonDefaults.Options),
        job.Token,
        job.CreatedAt,
        job.UpdatedAt,
        job.StartedAt,
        job.CompletedAt
    };
}
