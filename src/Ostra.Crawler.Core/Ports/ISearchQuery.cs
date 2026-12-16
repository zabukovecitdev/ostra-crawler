using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface ISearchQuery
{
    Task<IReadOnlyList<SearchHit>> Search(string text, int limit, CancellationToken ct);
}
