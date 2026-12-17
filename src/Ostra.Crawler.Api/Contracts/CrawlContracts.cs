using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Contracts;

public sealed record CreateCrawlRequest
{
    public string Url { get; init; } = string.Empty;
    public bool? RenderJs { get; init; }
    public int? MaxAgeSeconds { get; init; }
}

public sealed record CrawlSettingsDto(
    int? MaxDepth,
    int? MaxUrls,
    int MaxRedirects,
    bool FollowExternalLinks,
    string RedirectScope,
    string Result)
{
    public static CrawlSettingsDto From(CrawlSettings settings) => new(
        settings.MaxDepth,
        settings.MaxUrls,
        settings.MaxRedirects,
        settings.FollowExternalLinks,
        settings.RedirectScope.ToString().ToLowerInvariant(),
        settings.Result.ToString().ToLowerInvariant());
}

public sealed record CrawlStartedDto(Guid Token, int JobId, string Status, string StatusUrl, bool Cached);

public sealed record CrawlCountsDto(int Discovered, int Fetched, int Stored, int Indexed, int Failed, int Skipped)
{
    public static CrawlCountsDto From(JobLinkSummary links) => new(
        links.Total,
        links.Total - links.Queued - links.Fetching - links.Retrying,
        links.Parsing + links.Indexing + links.Indexed + links.NotIndexed,
        links.Indexed,
        links.Failed,
        links.Skipped);
}

public sealed record CrawlResultDto(
    int PageId,
    string FinalUrl,
    string? Title,
    int? StatusCode,
    bool Indexed,
    string? NotIndexedReason,
    string ContentUrl)
{
    public static CrawlResultDto From(JobLinkFacts link, string contentUrl) => new(
        link.Id,
        link.Url,
        link.Title,
        link.StatusCode,
        link.State == LinkState.Indexed,
        link.State == LinkState.NotIndexed ? LinkReasons.NotIndexed(link) : null,
        contentUrl);
}

public sealed record CrawlStatusDto(
    Guid Token,
    int JobId,
    string Url,
    string Status,
    bool Done,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    CrawlCountsDto Counts,
    int? Limit,
    CrawlSettingsDto Settings,
    CrawlResultDto? Result,
    string? Error)
{
    public static CrawlStatusDto From(CrawlJob job, CrawlStatus status, JobLinkSummary links, CrawlResultDto? result) => new(
        job.Token,
        job.Id,
        job.SeedUrls.Count > 0 ? job.SeedUrls[0] : string.Empty,
        status.Word,
        status.Done,
        job.CreatedAt,
        job.StartedAt,
        job.CompletedAt,
        CrawlCountsDto.From(links),
        job.Settings.Result == ResultKind.Page ? null : job.Settings.MaxUrls,
        CrawlSettingsDto.From(job.Settings),
        result,
        status.Error);
}
