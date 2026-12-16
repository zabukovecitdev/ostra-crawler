using FluentResults;
using SamoBot.Core.Ports;

namespace SamoBot.Core.Content;

public interface IMarkdownPipeline
{
    Task<Result<string>> Render(FetchedDocument document, CancellationToken ct);
}
