using System.Text;
using System.Text.RegularExpressions;

namespace Ostra.Crawler.Adapters.Markdown;

internal sealed partial class TextNormalizer
{
    private static readonly string[] EmptyLines = ["[]()", "![]()", "-"];

    private string _text;

    private TextNormalizer(string text) => _text = text;

    public static TextNormalizer Of(string text) => new(text);

    public TextNormalizer ConvertWindowsLineEndings()
    {
        _text = _text.Replace("\r\n", "\n");
        return this;
    }

    public TextNormalizer TrimTrailingWhitespaceOnEachLine()
    {
        _text = string.Join('\n', _text.Split('\n').Select(line => line.TrimEnd()));
        return this;
    }

    public TextNormalizer RemoveEmptyLinkImageOrBulletLines()
    {
        _text = string.Join('\n', _text.Split('\n').Where(line => !EmptyLines.Contains(line.Trim())));
        return this;
    }

    public TextNormalizer CollapseExtraBlankLines()
    {
        _text = ManyNewlines().Replace(_text, "\n\n");
        return this;
    }

    public TextNormalizer TrimAndEndWithSingleNewline()
    {
        _text = _text.Trim();
        _text = _text.Length == 0 ? string.Empty : _text + "\n";
        return this;
    }

    public TextNormalizer ApplyNormalization(NormalizationForm form)
    {
        _text = _text.Normalize(form);
        return this;
    }

    public string Build() => _text;

    [GeneratedRegex("\n{3,}")]
    private static partial Regex ManyNewlines();
}
