using FluentResults;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Core.Content;

public interface IMarkdownPipeline
{
    Task<Result<string>> Render(FetchedDocument document, CancellationToken ct);
}
