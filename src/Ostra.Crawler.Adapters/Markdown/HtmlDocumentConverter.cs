using FluentResults;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Markdown;

public sealed class HtmlDocumentConverter(IMarkdownConverter converter) : IDocumentConverter
{
    public bool Supports(FetchedDocument document)
    {
        var mediaType = StoredMediaTypes.MediaType(document.ContentType);
        return mediaType is null
               || StoredMediaTypes.IsHtml(mediaType)
               || (StoredMediaTypes.IsPlainText(mediaType) && StoredMediaTypes.LooksLikeHtml(document.Body));
    }

    public Result<string> ToMarkdown(FetchedDocument document) => Result.Ok(converter.Convert(document.Body, document.Url));
}
