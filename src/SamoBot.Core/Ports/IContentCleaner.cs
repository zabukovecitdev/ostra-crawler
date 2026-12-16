using FluentResults;

namespace SamoBot.Core.Ports;

public interface IContentCleaner
{
    Task<Result<string>> Clean(string markdown, Uri pageUrl, CancellationToken ct);
}
