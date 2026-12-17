using System.Text;
using FluentResults;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Core.Content;

public sealed class CrawlContentService(
    ICrawlJobRepository jobs,
    IPageReader pages,
    IContentStore store,
    IMarkdownPipeline markdown)
{
    public const int DefaultLimit = 10;

    public const int MaxLimit = 25;

    public async Task<Result<CrawlContentPage>> Read(Guid token, int afterPageId, int limit, CancellationToken ct)
    {
        var job = await jobs.FindByToken(token, ct);
        if (job.IsFailed)
        {
            return job.ToResult<CrawlContentPage>();
        }

        var stored = await pages.ListStoredPages(job.Value.Id, afterPageId, limit + 1, ct);
        var window = stored.Take(limit).ToList();
        var batch = (IsInFlight(job.Value) ? window.TakeWhile(page => page.Parsed) : window).ToList();
        var (items, skipped) = await RenderAll(batch, ct);
        var waiting = window.Count > batch.Count ? window[batch.Count] : null;
        if (waiting is not null)
        {
            skipped.Add(new SkippedPage(waiting.PageId, waiting.Copy.Url.AbsoluteUri, new NotParsedYetError().Message));
        }

        var next = batch.Count > 0 ? batch[^1].PageId : afterPageId;
        return Result.Ok(new CrawlContentPage(items, skipped, next, waiting is not null || stored.Count > limit));
    }

    private static bool IsInFlight(CrawlJob job) =>
        job.Status is CrawlJobStatus.Pending or CrawlJobStatus.Running or CrawlJobStatus.Paused;

    private async Task<(List<CrawledMarkdown> Items, List<SkippedPage> Skipped)> RenderAll(IReadOnlyList<StoredPage> batch, CancellationToken ct)
    {
        var items = new List<CrawledMarkdown>();
        var skipped = new List<SkippedPage>();
        foreach (var page in batch)
        {
            var rendered = await Render(page, ct);
            if (rendered.IsSuccess)
            {
                items.Add(rendered.Value);
            }
            else
            {
                skipped.Add(new SkippedPage(page.PageId, page.Copy.Url.AbsoluteUri, rendered.Errors[0].Message));
            }
        }

        return (items, skipped);
    }

    private async Task<Result<CrawledMarkdown>> Render(StoredPage page, CancellationToken ct)
    {
        if (!page.Parsed)
        {
            return Result.Fail<CrawledMarkdown>(new NotParsedYetError());
        }

        if (!page.Copy.Policy.Archive)
        {
            return Result.Fail<CrawledMarkdown>(new ArchiveForbiddenError());
        }

        await using var stream = await store.Load(page.Copy.ObjectName, ct);
        var body = await StoredContent.Read(stream, StoredContent.MaxBytes, ct);
        var document = new FetchedDocument(page.Copy.Url, page.Copy.ContentType ?? string.Empty, Encoding.UTF8.GetString(body.Bytes));
        var rendered = await markdown.Render(document, ct);
        return rendered.IsFailed
            ? rendered.ToResult<CrawledMarkdown>()
            : Result.Ok(new CrawledMarkdown(page.PageId, page.Copy.Url.AbsoluteUri, page.FetchedAt, rendered.Value, body.Truncated));
    }
}
