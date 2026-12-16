using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface IRobotsSource
{
    Task<RobotsRules> Download(string host, CancellationToken ct);
}
