using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Jobs;

public static class CrawlReadiness
{
    public static bool IsSettled(CrawlStatus status, JobLinkFacts? link) =>
        status.Done || link?.State is LinkState.Indexing or LinkState.Indexed or LinkState.NotIndexed;
}
