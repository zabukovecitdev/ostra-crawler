using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakeSearchIndex : ISearchIndex
{
    public List<IReadOnlyList<PageToIndex>> Calls { get; } = [];
    public List<IReadOnlyList<int>> Removed { get; } = [];

    public Task AddOrUpdate(IReadOnlyList<PageToIndex> pages, CancellationToken ct)
    {
        Calls.Add(pages);
        return Task.CompletedTask;
    }

    public Task Remove(IReadOnlyList<int> discoveredUrlIds, CancellationToken ct)
    {
        Removed.Add(discoveredUrlIds);
        return Task.CompletedTask;
    }
}
