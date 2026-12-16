using FluentResults;
using SamoBot.Core.Domain;
using SamoBot.Core.Ports;

namespace SamoBot.Tests.Fakes;

public sealed class FakePageReader : IPageReader
{
    public List<StoredPage> Stored { get; } = [];

    public Task<IReadOnlyList<StoredPage>> ListStoredPages(int crawlJobId, int afterPageId, int limit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<StoredPage>>(Stored.Where(page => page.PageId > afterPageId).Take(limit).ToList());

    public Task<PagedResult<PageSummary>> ListHostPages(string host, PageQuery query, CancellationToken ct) => throw new NotSupportedException();

    public Task<Result<PageDetail>> FindPage(int id, CancellationToken ct) => throw new NotSupportedException();

    public Task<Result<PagedResult<PageLinkItem>>> ListLinks(int id, LinkQuery query, CancellationToken ct) => throw new NotSupportedException();

    public Task<Result<StoredCopy>> FindStoredCopy(int id, CancellationToken ct) => throw new NotSupportedException();
}
