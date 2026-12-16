using FluentResults;
using SamoBot.Core.Ports;

namespace SamoBot.Adapters.Markdown;

public sealed class PassthroughContentCleaner : IContentCleaner
{
    public Task<Result<string>> Clean(string markdown, Uri pageUrl, CancellationToken ct) => Task.FromResult(Result.Ok(markdown));
}
