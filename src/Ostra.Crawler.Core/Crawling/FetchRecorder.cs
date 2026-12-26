using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Core.Crawling;

public sealed record RecordedFetch(string? ObjectName, TimeSpan Delay);

public sealed class FetchRecorder(
    IContentStore contentStore,
    IUrlFrontier frontier,
    PolitenessPolicy politeness,
    TimeProvider timeProvider)
{
    public async Task<RecordedFetch> Record(ClaimedUrl url, FetchResponse response, CrawlOutcome outcome, CancellationToken ct)
    {
        if (outcome is Deferred)
        {
            return await RecordDeferred(url, outcome, ct);
        }

        var objectName = await SaveContent(url, response, ct);
        var now = timeProvider.GetUtcNow();
        var pacing = politeness.Next(url, response);
        var update = outcome.ToUpdate(url, now) with { Pacing = pacing };
        await frontier.Complete(url, update, ToRecord(url, response, objectName, now), ct);
        return new RecordedFetch(objectName, pacing?.Delay ?? TimeSpan.FromMilliseconds(url.CrawlDelayMs));
    }

    private async Task<RecordedFetch> RecordDeferred(ClaimedUrl url, CrawlOutcome outcome, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        await frontier.Complete(url, outcome.ToUpdate(url, now), null, ct);
        return new RecordedFetch(null, TimeSpan.FromMilliseconds(url.CrawlDelayMs));
    }

    public Task RecordDisallowed(ClaimedUrl url, CancellationToken ct)
    {
        var update = new Disabled("robots").ToUpdate(url, timeProvider.GetUtcNow());
        return frontier.Complete(url, update, null, ct);
    }

    private async Task<string?> SaveContent(ClaimedUrl url, FetchResponse response, CancellationToken ct)
    {
        if (!response.IsSuccess || !response.IsStoredType || !response.HasContent)
        {
            return null;
        }

        return await contentStore.Save(url.Url, response.Content!, response.StoredContentType, ct);
    }

    private static FetchRecord ToRecord(ClaimedUrl url, FetchResponse response, string? objectName, DateTimeOffset now) => new()
    {
        FetchedAt = now,
        StatusCode = response.StatusCode,
        ContentType = response.ContentType,
        ContentLength = response.Content?.Length,
        BodyTruncated = response.BodyTruncated,
        ResponseTimeMs = response.ResponseTimeMs,
        ObjectName = objectName,
        FinalUrl = url.Url,
        ResponseHeaders = response.ResponseHeaders
    };
}
