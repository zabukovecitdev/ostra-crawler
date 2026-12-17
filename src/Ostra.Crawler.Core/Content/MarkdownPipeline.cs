using FluentResults;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Core.Content;

public sealed class MarkdownPipeline(IEnumerable<IDocumentConverter> converters, IContentCleaner cleaner) : IMarkdownPipeline
{
    public async Task<Result<string>> Render(FetchedDocument document, CancellationToken ct)
    {
        var converter = converters.FirstOrDefault(candidate => candidate.Supports(document));
        if (converter is null)
        {
            return Result.Fail(new UnsupportedContentError(document.ContentType));
        }

        var converted = converter.ToMarkdown(document);
        return converted.IsFailed ? converted : await cleaner.Clean(converted.Value, document.Url, ct);
    }
}
