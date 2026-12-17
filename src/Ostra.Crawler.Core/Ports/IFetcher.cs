using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface IFetcher
{
    bool Supports(ClaimedUrl url);

    Task<FetchResponse> Fetch(ClaimedUrl url, CancellationToken ct);
}
