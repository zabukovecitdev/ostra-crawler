using System.Text;

namespace Ostra.Crawler.Adapters.Markdown;

internal static class TextNormalizer
{
    public static string Normalize(string text) => ApplyNfkc(text);

    private static string ApplyNfkc(string text) => text.Normalize(NormalizationForm.FormKC);
}
