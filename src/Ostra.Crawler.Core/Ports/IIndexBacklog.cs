using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface IIndexBacklog
{
    Task<IReadOnlyList<PageToIndex>> Claim(int batchSize, TimeSpan lease, CancellationToken ct);

    Task MarkIndexed(IReadOnlyList<int> pageIds, CancellationToken ct);
}
