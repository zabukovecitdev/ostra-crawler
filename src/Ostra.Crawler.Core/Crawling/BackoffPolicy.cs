namespace Ostra.Crawler.Core.Crawling;

public static class BackoffPolicy
{
    private static readonly TimeSpan BaseDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromHours(1);
    private static readonly TimeSpan[] ConnectionDelays =
    [
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10)
    ];
    private const int MaxExponent = 10;

    public static TimeSpan DelayFor(int failCount)
    {
        var exponent = Math.Clamp(failCount, 0, MaxExponent);
        var delay = BaseDelay * Math.Pow(2, exponent);
        return delay > MaxDelay ? MaxDelay : delay;
    }

    public static TimeSpan DelayForConnection(int failCount) =>
        failCount >= 0 && failCount < ConnectionDelays.Length ? ConnectionDelays[failCount] : DelayFor(failCount);
}
