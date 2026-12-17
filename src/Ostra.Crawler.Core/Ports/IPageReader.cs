using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface IPageReader
{
    Task<IReadOnlyList<StoredPage>> ListStoredPages(int crawlJobId, int afterPageId, int limit, CancellationToken ct);
}
