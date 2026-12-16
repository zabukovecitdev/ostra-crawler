using FluentResults;
using SamoBot.Core.Domain;
using SamoBot.Core.Ports;

namespace SamoBot.Adapters.Markdown;

public sealed class TextDocumentConverter : IDocumentConverter
{
    public bool Supports(FetchedDocument document)
    {
        var mediaType = StoredMediaTypes.MediaType(document.ContentType);
        return StoredMediaTypes.IsMarkdown(mediaType) || StoredMediaTypes.IsPlainText(mediaType);
    }

    public Result<string> ToMarkdown(FetchedDocument document) => Result.Ok(document.Body);
}
