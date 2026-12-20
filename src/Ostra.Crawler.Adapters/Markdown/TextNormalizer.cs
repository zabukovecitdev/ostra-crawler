using System.Text;

namespace Ostra.Crawler.Adapters.Markdown;

internal static class TextNormalizer
{
    public static string Normalize(string text) => ApplyNfc(text);

    private static string ApplyNfc(string text) => text.Normalize(NormalizationForm.FormC);
}
