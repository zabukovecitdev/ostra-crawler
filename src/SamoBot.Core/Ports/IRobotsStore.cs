using FluentResults;
using SamoBot.Core.Domain;

namespace SamoBot.Core.Ports;

public interface IRobotsStore
{
    Task<Result<RobotsRules>> Find(string host, CancellationToken ct);

    Task Save(RobotsRules rules, CancellationToken ct);
}
