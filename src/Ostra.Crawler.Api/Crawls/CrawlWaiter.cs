using FluentResults;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Crawls;

public sealed class CrawlWaiter(TimeProvider time, IHostApplicationLifetime lifetime)
{
    private static readonly TimeSpan[] Backoff = [TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)];

    public async Task<Result<CrawlProgress>> Wait(Func<CancellationToken, Task<Result<CrawlProgress>>> read, TimeSpan timeout, CancellationToken ct)
    {
        using var deadline = new CancellationTokenSource(timeout, time);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, lifetime.ApplicationStopping, deadline.Token);
        var progress = await read(ct);
        var round = 0;
        while (progress.IsSuccess && !IsSettled(progress.Value) && await Pause(Backoff[Math.Min(round, Backoff.Length - 1)], stop.Token))
        {
            round++;
            progress = await read(ct);
        }

        return progress;
    }

    private static bool IsSettled(CrawlProgress progress) => CrawlReadiness.IsSettled(progress.Status, progress.PageLink);

    private async Task<bool> Pause(TimeSpan delay, CancellationToken stop)
    {
        try
        {
            await Task.Delay(delay, time, stop);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
