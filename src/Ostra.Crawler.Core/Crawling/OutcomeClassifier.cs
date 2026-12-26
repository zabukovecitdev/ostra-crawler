using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Crawling;

public static class OutcomeClassifier
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan RecrawlInterval = TimeSpan.FromDays(1);

    public static CrawlOutcome Classify(FetchResponse response, int failCount) => response switch
    {
        { IsBlocked: true } => new Blocked(),
        { RendererUnavailable: true } => new Deferred(WaitFor(response)),
        _ => ClassifyStatus(response, failCount)
    };

    private static TimeSpan WaitFor(FetchResponse response) =>
        response.RetryAfter is { } wait && wait > TimeSpan.Zero ? wait : ChromeCircuit.Cooldown;

    private static CrawlOutcome ClassifyStatus(FetchResponse response, int failCount) => response.StatusCode switch
    {
        >= 200 and <= 299 => new Succeeded(RecrawlInterval),
        301 or 302 or 303 or 307 or 308 when HasLocation(response) => new Redirected(response.RedirectLocation!),
        0 or 429 or (>= 500 and <= 599) => ClassifyFailure(response, failCount),
        var code => new Disabled($"http-{code}")
    };

    private static CrawlOutcome ClassifyFailure(FetchResponse response, int failCount)
    {
        if (failCount + 1 >= MaxFailures)
        {
            return new Disabled("max-failures");
        }

        var reason = response.StatusCode == 0 ? response.Error ?? "network-error" : $"http-{response.StatusCode}";
        return new RetryLater(reason, DelayFor(response, failCount));
    }

    private static TimeSpan DelayFor(FetchResponse response, int failCount) =>
        IsConnectionRetry(response) ? BackoffPolicy.DelayForConnection(failCount) : BackoffPolicy.DelayFor(failCount);

    private static bool IsConnectionRetry(FetchResponse response) =>
        response.StatusCode == 0 && response.ConnectionFailed && !IsTimeout(response.Error);

    private static bool IsTimeout(string? error) =>
        string.Equals(error, "timeout", StringComparison.OrdinalIgnoreCase);

    private static bool HasLocation(FetchResponse response) => !string.IsNullOrEmpty(response.RedirectLocation);
}
