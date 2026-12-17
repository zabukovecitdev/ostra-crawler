using FluentResults;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface IRobotsStore
{
    Task<Result<RobotsRules>> Find(string host, CancellationToken ct);

    Task Save(RobotsRules rules, CancellationToken ct);
}
