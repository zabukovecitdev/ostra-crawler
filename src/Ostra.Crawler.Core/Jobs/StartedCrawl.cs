using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Jobs;

public sealed record StartedCrawl(CrawlJob Job, bool Cached);

public sealed record PageCrawlRequest(NewCrawlJob Job, PageKey Key, int? MaxAgeSeconds = null);
