namespace Ostra.Crawler.Core.Content;

public sealed record MarkdownSlice(string Text, int TotalChars, int? NextOffset)
{
    public static MarkdownSlice Cut(string markdown, int offset, int maxChars)
    {
        var start = Math.Clamp(offset, 0, markdown.Length);
        var limit = start + Math.Max(1, maxChars);
        if (limit >= markdown.Length)
        {
            return new MarkdownSlice(markdown[start..], markdown.Length, null);
        }

        var end = Boundary(markdown, start, limit);
        return new MarkdownSlice(markdown[start..end], markdown.Length, end);
    }

    private static int Boundary(string markdown, int start, int limit)
    {
        var paragraph = markdown.LastIndexOf("\n\n", limit - 1, limit - start, StringComparison.Ordinal);
        if (paragraph >= 0)
        {
            return paragraph + 2;
        }

        var newline = markdown.LastIndexOf('\n', limit - 1, limit - start);
        if (newline >= 0)
        {
            return newline + 1;
        }

        return char.IsHighSurrogate(markdown[limit - 1]) ? limit - 1 : limit;
    }
}
