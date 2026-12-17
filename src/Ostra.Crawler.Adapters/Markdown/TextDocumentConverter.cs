using FluentResults;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Markdown;

public sealed class TextDocumentConverter : IDocumentConverter
{
    public bool Supports(FetchedDocument document)
    {
        var mediaType = StoredMediaTypes.MediaType(document.ContentType);
        return StoredMediaTypes.IsMarkdown(mediaType) || StoredMediaTypes.IsPlainText(mediaType);
    }

    public Result<string> ToMarkdown(FetchedDocument document) => Result.Ok(document.Body);
}
