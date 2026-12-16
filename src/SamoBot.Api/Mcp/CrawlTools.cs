using System.ComponentModel;
using System.Security.Claims;
using ModelContextProtocol.Server;
using SamoBot.Api.Contracts;
using SamoBot.Api.Crawls;
using SamoBot.Core.Content;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;

namespace SamoBot.Api.Mcp;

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
    [Description("Starts crawling a site and returns a crawl id. Calling it again with the same conversation id and URL returns the same crawl.")]
    public async Task<CrawlStarted> StartCrawl(
        [Description("The absolute http or https URL to crawl")] string url,
        [Description("A UUID that your client generates once per conversation; it makes retries safe")] Guid conversationId,
        [Description("The scope: page (this page only) or site (the whole site, from its sitemap)")] string scope = "page",
        [Description("Render the page with a browser, for pages that need JavaScript")] bool renderJs = false,
        [Description("Optional limit of pages, site scope only")] int? linkLimit = null,
        CancellationToken cancellationToken = default)
    {
        var request = new CreateCrawlRequest
        {
            ConversationId = conversationId,
            Scope = scope,
            Url = url,
            RenderJs = renderJs,
            LinkLimit = linkLimit
        };
        var owner = http.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var job = (await starter.Start(request, owner, cancellationToken)).OrThrow();
        return new CrawlStarted(job.Token, CrawlStatusService.Describe(job, null, CrawlStatusService.SeedingOf(job)).Word);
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
