using HtmlAgilityPack;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Adapters.Html;

internal static class PageReferences
{
    public static IReadOnlyList<ParsedImage> Images(HtmlDocument document) =>
        document.Nodes("//img")
            .Select(ToImage)
            .Where(image => !string.IsNullOrWhiteSpace(image.Src))
            .ToList();

    private static ParsedImage ToImage(HtmlNode image) => new()
    {
        Src = image.GetAttributeValue("src", string.Empty),
        Alt = image.GetAttributeValue("alt", string.Empty),
        Title = image.GetAttributeValue("title", string.Empty),
        Width = image.GetAttributeValue("width", string.Empty),
        Height = image.GetAttributeValue("height", string.Empty)
    };
}
