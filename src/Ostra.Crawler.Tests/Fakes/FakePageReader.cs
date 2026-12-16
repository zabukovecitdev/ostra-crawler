using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakePageReader : IPageReader
{
    public List<StoredPage> Stored { get; } = [];

    public Task<IReadOnlyList<StoredPage>> ListStoredPages(int crawlJobId, int afterPageId, int limit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<StoredPage>>(Stored.Where(page => page.PageId > afterPageId).Take(limit).ToList());
}
