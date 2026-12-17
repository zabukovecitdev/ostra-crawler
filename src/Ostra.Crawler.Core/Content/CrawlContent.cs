namespace Ostra.Crawler.Core.Content;

public sealed record CrawledMarkdown(int PageId, string Url, DateTimeOffset FetchedAt, string Markdown, bool Truncated);

public sealed record SkippedPage(int PageId, string Url, string Reason);

public sealed record CrawlContentPage(
    IReadOnlyList<CrawledMarkdown> Items,
    IReadOnlyList<SkippedPage> Skipped,
    int NextCursor,
    bool HasMore);
