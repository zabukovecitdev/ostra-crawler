using System.ComponentModel;
using System.Security.Claims;
using ModelContextProtocol.Server;
using Ostra.Crawler.Api.Crawls;

namespace Ostra.Crawler.Api.Mcp;

[McpServerToolType]
public sealed class FetchTools(PageFetcher fetcher, FetchPageOptions options, IHttpContextAccessor http)
{
    public const string Name = "fetch_page";

    [McpServerTool(Name = Name, Idempotent = true, OpenWorld = true)]
    [Description("Fetches one web page and returns it as cleaned Markdown. A recent copy is returned without fetching the page again. " +
        "By default it waits up to waitSeconds for the crawl. Set wait to false to start the crawl and return its id at once, then read it " +
        "with get_crawl_status and get_crawl_content. If the page is not ready in time (done is false), call fetch_page again with the same " +
        "url to keep waiting; the page is fetched only once. When nextOffset is set, call again with offset = nextOffset for the rest of the page.")]
    public async Task<FetchedPage> FetchPage(
        [Description("The absolute http or https URL of the page")] string url,
        [Description("Render the page with a browser, for pages that need JavaScript")] bool renderJs = false,
        [Description("Accept a stored copy up to this many seconds old (default 3600, at least 300)")] int? maxAgeSeconds = null,
        [Description("Wait for the result (default true). False returns at once with the crawl id")] bool wait = true,
        [Description("How long to wait when wait is true, in seconds (default 30, at most 55)")] int? waitSeconds = null,
        [Description("The largest Markdown slice to return, in characters (default 20000, 1000 to 100000)")] int? maxChars = null,
        [Description("Character offset into the Markdown; pass nextOffset of the previous call to read on")] int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var request = new FetchPageRequest(
            url,
            renderJs,
            maxAgeSeconds,
            wait ? options.WaitFor(waitSeconds) : null,
            options.CharsFor(maxChars),
            Math.Max(offset, 0));
        var owner = http.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return (await fetcher.Fetch(request, owner, cancellationToken)).OrThrow();
    }
}
