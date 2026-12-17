namespace Ostra.Crawler.Core.Domain;

public sealed class CrawlLimits
{
    public const string SectionName = "Crawler";

    public int MaxUrlsPerJob { get; set; } = 50_000;
    public int MaxActiveCrawlsPerClient { get; set; } = 5;
    public int DefaultFreshnessSeconds { get; set; } = 3600;
    public int MinFreshnessSeconds { get; set; } = 300;
    public int FailureFreshnessSeconds { get; set; } = 300;
    public int StalePendingSeconds { get; set; } = 60;

    public int Cap(int? maxUrls) => Math.Min(maxUrls ?? MaxUrlsPerJob, MaxUrlsPerJob);

    public TimeSpan FreshnessFor(int? maxAgeSeconds) =>
        TimeSpan.FromSeconds(Math.Max(maxAgeSeconds ?? DefaultFreshnessSeconds, MinFreshnessSeconds));

    public TimeSpan FailureFreshness => TimeSpan.FromSeconds(FailureFreshnessSeconds);

    public TimeSpan StalePending => TimeSpan.FromSeconds(StalePendingSeconds);
}
