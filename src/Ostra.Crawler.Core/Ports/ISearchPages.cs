using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface ISearchPages
{
    Task<SearchPage> Search(SearchRequest request, CancellationToken ct);
}
