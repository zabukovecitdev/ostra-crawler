namespace Ostra.Crawler.Core.Domain;

public sealed record StoredPage(int PageId, StoredCopy Copy, DateTimeOffset FetchedAt, bool Parsed = true);
