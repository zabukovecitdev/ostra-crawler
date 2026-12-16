using Ostra.Crawler.Core.Directives;

namespace Ostra.Crawler.Core.Domain;

public sealed record StoredCopy(string ObjectName, Uri Url, PagePolicy Policy, string? ContentType, bool CutAtCrawl = false);
