using System.Text;
using ReverseMarkdown;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Markdown;

public sealed class ReverseMarkdownConverter : IMarkdownConverter
{
    private static readonly Config Settings = new()
    {
        GithubFlavored = true,
        Tags = { Unknown = Config.UnknownTagsOption.Bypass },
        Links = { SmartHref = true },
        Images = { Base64Handling = Config.Base64ImageHandling.Skip },
        Formatting = { RemoveComments = true, EscapeLineStarts = true, ListBulletChar = '-' }
    };

    public string Convert(string html, Uri pageUrl)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var markdown = new Converter(Settings).Convert(HtmlCleaner.Clean(html, pageUrl));
        return TextNormalizer.Of(markdown)
            .ConvertWindowsLineEndings()
            .TrimTrailingWhitespaceOnEachLine()
            .RemoveEmptyLinkImageOrBulletLines()
            .CollapseExtraBlankLines()
            .TrimAndEndWithSingleNewline()
            .ApplyNormalization(NormalizationForm.FormC)
            .Build();
    }
}
