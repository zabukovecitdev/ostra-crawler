using FluentResults;
using SamoBot.Core.Common;
using SamoBot.Core.Jobs;
using System.Text.Json;
using Dapper;
using Npgsql;
using SamoBot.Core.Domain;
using SamoBot.Core.Ports;

namespace SamoBot.Adapters.Postgres;

public sealed class PostgresCrawlJobRepository(NpgsqlDataSource dataSource) : ICrawlJobRepository
{
    private const string Columns = $"""
        j."Id", j."OwnerUserId", j."SeedUrls", j."AllowedHosts", j."UseJsRendering", j."Mode", j."Settings", j."Token",
        {SeedSql.SeededAt} AS "SitemapSeededAt", {SeedSql.UrlCount} AS "SitemapUrlCount",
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

    private const string GetByKeySql = $"""
        SELECT {Columns} FROM "{TableNames.CrawlJobs}" j
        WHERE j."IdempotencyKey" = @Key AND j."Status" NOT IN ('Failed', 'Cancelled')
        """;

    private const int ActiveCapRetryAfterSeconds = 60;

    private const string LockOwnerSql = "SELECT pg_advisory_xact_lock(hashtextextended(@Owner, 0))";

    private const string CountActiveSql = $"""
        SELECT count(*) FROM "{TableNames.CrawlJobs}" WHERE "OwnerUserId" = @Owner AND "Status" IN ('Pending', 'Running')
        """;

    private const string InsertKeyedSql = $"""
        INSERT INTO "{TableNames.CrawlJobs}"
            ("OwnerUserId", "Status", "SeedUrls", "AllowedHosts", "UseJsRendering", "Mode", "Settings", "Token", "CreatedAt", "UpdatedAt",
             "ConversationId", "IdempotencyKey")
        VALUES
            (@OwnerUserId, @Status, @SeedUrls, @AllowedHosts, @UseJsRendering, @Mode, @Settings::jsonb, @Token, @CreatedAt, @UpdatedAt,
             @ConversationId, @Key)
        ON CONFLICT ("IdempotencyKey") WHERE "IdempotencyKey" IS NOT NULL AND "Status" NOT IN ('Failed', 'Cancelled') DO NOTHING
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
          AND (NOT {JobSettingsSql.SeedFromSitemap} OR {SeedSql.AllowedHostsSeeded})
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

    public async Task<Result<CrawlJob>> FindActiveByKey(CrawlKey key, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var job = await connection.QuerySingleOrDefaultAsync<CrawlJob>(new CommandDefinition(GetByKeySql, new { Key = key.Hash }, cancellationToken: ct));
        return job is null ? Result.Fail<CrawlJob>(new NotFoundError("No active crawl has this key.")) : Result.Ok(job);
    }

    public async Task<Result<int>> InsertKeyed(CrawlJob job, CrawlKey key, int maxActivePerOwner, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (job.OwnerUserId is { } owner)
        {
            await connection.ExecuteAsync(new CommandDefinition(LockOwnerSql, new { Owner = owner }, transaction, cancellationToken: ct));
            var active = await connection.ExecuteScalarAsync<int>(new CommandDefinition(CountActiveSql, new { Owner = owner }, transaction, cancellationToken: ct));
            if (active >= maxActivePerOwner)
            {
                return Result.Fail<int>(new TooManyRequestsError($"This client already has {active} crawls queued or running.", ActiveCapRetryAfterSeconds));
            }
        }

        var parameters = new DynamicParameters(Parameters(job));
        parameters.Add("ConversationId", key.ConversationId);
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
