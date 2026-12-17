using FluentResults;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Crawls;

public sealed record FetchPageRequest(string Url, bool RenderJs, int? MaxAgeSeconds, TimeSpan? WaitFor, int MaxChars, int Offset);

public sealed record FetchedPage(
    Guid CrawlId,
    string Status,
    bool Done,
    string? Error,
    bool Cached,
    string? Url,
    DateTimeOffset? FetchedAt,
    string? Markdown,
    int? TotalChars,
    int? NextOffset,
    bool Truncated,
    string? SkippedReason);

public sealed class PageFetcher(CrawlStarter starter, CrawlProgressReader progress, CrawlWaiter waiter, CrawlContentService content)
{
    public async Task<Result<FetchedPage>> Fetch(FetchPageRequest request, string? owner, CancellationToken ct)
    {
        var crawl = new CreateCrawlRequest { Url = request.Url, RenderJs = request.RenderJs, MaxAgeSeconds = request.MaxAgeSeconds };
        var started = await starter.Start(crawl, owner, ct);
        if (started.IsFailed)
        {
            return started.ToResult<FetchedPage>();
        }

        var (job, cached) = started.Value;
        var read = request.WaitFor is { } timeout
            ? await waiter.Wait(token => progress.Read(job.Token, token), timeout, ct)
            : await progress.Read(job.Token, ct);
        if (read.IsFailed)
        {
            return read.ToResult<FetchedPage>();
        }

        var state = read.Value;
        return CrawlReadiness.IsSettled(state.Status, state.PageLink) && CrawlStatusService.HasStoredPage(state.PageLink)
            ? await Ready(state, cached, request, ct)
            : Result.Ok(Pending(state, cached));
    }

    private static FetchedPage Pending(CrawlProgress state, bool cached) =>
        new(state.Job.Token, state.Status.Word, state.Status.Done, state.Status.Error, cached, null, null, null, null, null, false, null);

    private async Task<Result<FetchedPage>> Ready(CrawlProgress state, bool cached, FetchPageRequest request, CancellationToken ct)
    {
        var read = await content.Read(state.Job.Token, 0, 1, ct);
        if (read.IsFailed)
        {
            return read.ToResult<FetchedPage>();
        }

        var done = Pending(state, cached) with { Status = CrawlStatusService.Completed, Done = true, Error = null };
        var (items, skippedPages) = (read.Value.Items, read.Value.Skipped);
        if (items.Count == 0)
        {
            var skipped = skippedPages.Count > 0 ? skippedPages[0] : null;
            return Result.Ok(done with { Url = skipped?.Url, SkippedReason = skipped?.Reason ?? "No page was stored." });
        }

        var page = items[0];
        var slice = MarkdownSlice.Cut(page.Markdown, request.Offset, request.MaxChars);
        return Result.Ok(done with
        {
            Url = page.Url,
            FetchedAt = page.FetchedAt,
            Markdown = slice.Text,
            TotalChars = slice.TotalChars,
            NextOffset = slice.NextOffset,
            Truncated = page.Truncated
        });
    }
}
