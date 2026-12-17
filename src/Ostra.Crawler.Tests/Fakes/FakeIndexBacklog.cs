using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakeIndexBacklog(params PageToIndex[] due) : IIndexBacklog
{
    public int? LastBatchSize { get; private set; }
    public List<int> Indexed { get; } = [];

    public Task<IReadOnlyList<PageToIndex>> Claim(int batchSize, TimeSpan lease, CancellationToken ct)
    {
        LastBatchSize = batchSize;
        return Task.FromResult<IReadOnlyList<PageToIndex>>(due);
    }

    public Task MarkIndexed(IReadOnlyList<int> pageIds, CancellationToken ct)
    {
        Indexed.AddRange(pageIds);
        return Task.CompletedTask;
    }
}
