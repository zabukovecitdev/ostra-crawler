namespace Ostra.Crawler.Core.Domain;

public sealed class CrawlLimits
{
    public const string SectionName = "Crawler";

    public int MaxUrlsPerJob { get; set; } = 50_000;
    public int MaxActiveCrawlsPerClient { get; set; } = 5;

    public int Cap(int? maxUrls) => Math.Min(maxUrls ?? MaxUrlsPerJob, MaxUrlsPerJob);
}
