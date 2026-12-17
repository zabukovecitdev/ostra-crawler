using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Jobs;

public sealed record StartedCrawl(CrawlJob Job, bool Cached);

public sealed record PageCrawlRequest(NewCrawlJob Job, PageKey Key, int? MaxAgeSeconds = null);

public sealed record ReuseWindow(DateTimeOffset FreshSince, DateTimeOffset FailureFreshSince, DateTimeOffset PendingSince);

public sealed record KeyedInsertRules(int MaxActivePerOwner, DateTimeOffset StalePendingBefore);
