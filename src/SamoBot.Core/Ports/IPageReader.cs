using SamoBot.Core.Domain;

namespace SamoBot.Core.Ports;

public interface IPageReader
{
    Task<IReadOnlyList<StoredPage>> ListStoredPages(int crawlJobId, int afterPageId, int limit, CancellationToken ct);
}
