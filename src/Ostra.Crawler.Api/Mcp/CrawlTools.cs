using System.ComponentModel;
using ModelContextProtocol.Server;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Mcp;

public sealed record CrawlProgressView(
    Guid CrawlId,
    string Status,
    bool Done,
    string? Error,
    CrawlCountsDto Counts,
    int? Limit,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

[McpServerToolType]
public sealed class CrawlTools(
    CrawlProgressReader progress,
    CrawlContentService content)
{
    [McpServerTool(Name = "get_crawl_status", ReadOnly = true)]
    [Description("Returns the progress of a crawl started by fetch_page: its status, whether it is done, and counts of pages found, fetched, stored and failed.")]
    public async Task<CrawlProgressView> GetCrawlStatus(
        [Description("The crawlId returned by fetch_page")] Guid crawlId,
        CancellationToken cancellationToken = default)
    {
        var (job, status, links, _) = (await progress.Read(crawlId, cancellationToken)).OrThrow();
        return new CrawlProgressView(
            job.Token,
            status.Word,
            status.Done,
            status.Error,
            CrawlCountsDto.From(links),
            job.Settings.Result == ResultKind.Page ? null : job.Settings.MaxUrls,
            job.CreatedAt,
            job.CompletedAt);
    }

    [McpServerTool(Name = "get_crawl_content", ReadOnly = true)]
    [Description("Returns the cleaned Markdown of a crawl started by fetch_page, whole pages a few at a time. Pass nextCursor back as cursor while hasMore is true. Pages that could not be converted are listed under skipped.")]
    public async Task<CrawlContentPage> GetCrawlContent(
        [Description("The crawlId returned by fetch_page")] Guid crawlId,
        [Description("The nextCursor of the previous call; 0 to start")] int cursor = 0,
        [Description("How many pages to return (1 to 25, default 10)")] int limit = CrawlContentService.DefaultLimit,
        CancellationToken cancellationToken = default) =>
        (await content.Read(crawlId, Math.Max(cursor, 0), Math.Clamp(limit, 1, CrawlContentService.MaxLimit), cancellationToken)).OrThrow();
}
