using SamoBot.Core.Domain;
using SamoBot.Core.Ports;

namespace SamoBot.Adapters.Markdown;

public sealed class MarkdownContentCleaner(IMarkdownConverter converter) : IContentCleaner
{
    public Task<CleanedContent> Clean(FetchedDocument document, CancellationToken ct)
    {
        var markdown = IsHtml(document) ? converter.Convert(document.Body, document.Url) : document.Body;
        return Task.FromResult(CleanedContent.Of(markdown));
    }

    private static bool IsHtml(FetchedDocument document)
    {
        var mediaType = StoredMediaTypes.MediaType(document.ContentType);
        if (StoredMediaTypes.IsMarkdown(mediaType))
        {
            return false;
        }

        return !StoredMediaTypes.IsPlainText(mediaType) || StoredMediaTypes.LooksLikeHtml(document.Body);
    }
}
