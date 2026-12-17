using System.ComponentModel;
using System.Security.Claims;
using ModelContextProtocol.Server;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Mcp;

public sealed record CrawlStarted(Guid CrawlId, string Status);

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
    CrawlStarter starter,
    CrawlProgressReader progress,
    CrawlContentService content,
    IHttpContextAccessor http)
{
    [McpServerTool(Name = "start_crawl")]
    [Description("Fetches one page and returns a crawl id. Calling it again with the same conversation id and URL returns the same crawl.")]
    public async Task<CrawlStarted> StartCrawl(
        [Description("The absolute http or https URL to crawl")] string url,
        [Description("A UUID that your client generates once per conversation; it makes retries safe")] Guid conversationId,
        [Description("Render the page with a browser, for pages that need JavaScript")] bool renderJs = false,
        CancellationToken cancellationToken = default)
    {
        var request = new CreateCrawlRequest
        {
            ConversationId = conversationId,
            Url = url,
            RenderJs = renderJs
        };
        var owner = http.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var job = (await starter.Start(request, owner, cancellationToken)).OrThrow();
        return new CrawlStarted(job.Token, CrawlStatusService.Describe(job, null).Word);
    }

    [McpServerTool(Name = "get_crawl_status", ReadOnly = true)]
    [Description("Returns the progress of a crawl: its status, whether it is done, and counts of pages found, fetched, stored and failed.")]
    public async Task<CrawlProgressView> GetCrawlStatus(
        [Description("The crawl id returned by start_crawl")] Guid crawlId,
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
    [Description("Returns the cleaned Markdown of the crawled pages, a few at a time. Pass nextCursor back as cursor while hasMore is true. Pages that could not be converted are listed under skipped.")]
    public async Task<CrawlContentPage> GetCrawlContent(
        [Description("The crawl id returned by start_crawl")] Guid crawlId,
        [Description("The nextCursor of the previous call; 0 to start")] int cursor = 0,
        [Description("How many pages to return (1 to 25, default 10)")] int limit = CrawlContentService.DefaultLimit,
        CancellationToken cancellationToken = default) =>
        (await content.Read(crawlId, Math.Max(cursor, 0), Math.Clamp(limit, 1, CrawlContentService.MaxLimit), cancellationToken)).OrThrow();
}
