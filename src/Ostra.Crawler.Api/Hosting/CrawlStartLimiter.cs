using System.Threading.RateLimiting;
using FluentResults;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Api.Hosting;

public sealed class CrawlStartLimiter : ICrawlStartGate, IDisposable
{
    private const int FallbackRetryAfterSeconds = 60;

    private readonly PartitionedRateLimiter<string> _buckets;

    public CrawlStartLimiter(RateLimitOptions limits) =>
        _buckets = PartitionedRateLimiter.Create<string, string>(client =>
            RateLimitPartition.GetTokenBucketLimiter(client, _ => RateLimitingExtensions.Bucket(limits.CrawlStartPermitsPerMinute)));

    public Result TryAdmit(string? owner)
    {
        using var lease = _buckets.AttemptAcquire($"crawl-start:{owner ?? "anonymous"}");
        if (lease.IsAcquired)
        {
            return Result.Ok();
        }

        var retryAfter = lease.TryGetMetadata(MetadataName.RetryAfter, out var delay)
            ? (int)Math.Ceiling(delay.TotalSeconds)
            : FallbackRetryAfterSeconds;
        return Result.Fail(new TooManyRequestsError($"Too many crawls started. Slow down and retry in {Math.Max(1, retryAfter)} seconds.", retryAfter));
    }

    public void Dispose() => _buckets.Dispose();
}
