using FluentResults;
using SamoBot.Core.Domain;

namespace SamoBot.Core.Ports;

public interface IJobProgressReader
{
    Task<Result<JobProgressData>> Read(int crawlJobId, CancellationToken ct);
}
