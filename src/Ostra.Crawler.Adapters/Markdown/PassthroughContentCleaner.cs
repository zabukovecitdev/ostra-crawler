using FluentResults;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Markdown;

public sealed class PassthroughContentCleaner : IContentCleaner
{
    public Task<Result<string>> Clean(string markdown, Uri pageUrl, CancellationToken ct) => Task.FromResult(Result.Ok(markdown));
}
