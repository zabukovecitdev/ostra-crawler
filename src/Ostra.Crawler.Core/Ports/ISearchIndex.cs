using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface ISearchIndex
{
    Task AddOrUpdate(IReadOnlyList<PageToIndex> pages, CancellationToken ct);

    Task Remove(IReadOnlyList<int> discoveredUrlIds, CancellationToken ct);
}
