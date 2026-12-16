using FluentResults;
using SamoBot.Core.Domain;

namespace SamoBot.Core.Ports;

public interface IPageReader
{
    Task<PagedResult<PageSummary>> ListHostPages(string host, PageQuery query, CancellationToken ct);

    Task<Result<PageDetail>> FindPage(int id, CancellationToken ct);

    Task<Result<PagedResult<PageLinkItem>>> ListLinks(int id, LinkQuery query, CancellationToken ct);

    Task<Result<StoredCopy>> FindStoredCopy(int id, CancellationToken ct);

    Task<IReadOnlyList<StoredPage>> ListStoredPages(int crawlJobId, int afterPageId, int limit, CancellationToken ct);
}
