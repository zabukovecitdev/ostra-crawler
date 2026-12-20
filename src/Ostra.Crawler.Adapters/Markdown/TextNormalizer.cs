using System.Globalization;
using System.Text;

namespace Ostra.Crawler.Adapters.Markdown;

internal static class TextNormalizer
{
    public static string Normalize(string text) => RemoveAccents(text);

    private static string RemoveAccents(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormKD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
