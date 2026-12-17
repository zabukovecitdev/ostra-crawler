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

        var end = BlockBoundary(markdown, start, limit) ?? LineBoundary(markdown, start, limit);
        return new MarkdownSlice(markdown[start..end], markdown.Length, end);
    }

    private static int? BlockBoundary(string markdown, int start, int limit)
    {
        int? best = null;
        var inFence = false;
        var previousBlank = false;
        for (var lineStart = start; lineStart <= limit && lineStart < markdown.Length;)
        {
            var next = NextLine(markdown, lineStart);
            var line = markdown.AsSpan(lineStart, next - lineStart).TrimEnd();
            best = !inFence && lineStart > start && StartsBlock(line, previousBlank) ? lineStart : best;
            inFence ^= IsFence(line);
            previousBlank = line.IsEmpty;
            lineStart = next;
        }

        return best;
    }

    private static int LineBoundary(string markdown, int start, int limit)
    {
        var newline = markdown.LastIndexOf('\n', limit - 1, limit - start);
        if (newline >= start)
        {
            return newline + 1;
        }

        return char.IsHighSurrogate(markdown[limit - 1]) ? limit - 1 : limit;
    }

    private static int NextLine(string markdown, int lineStart)
    {
        var newline = markdown.IndexOf('\n', lineStart);
        return newline < 0 ? markdown.Length : newline + 1;
    }

    private static bool StartsBlock(ReadOnlySpan<char> line, bool previousBlank) =>
        !line.IsEmpty && (previousBlank || line[0] == '#');

    private static bool IsFence(ReadOnlySpan<char> line)
    {
        var trimmed = line.TrimStart();
        return trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal);
    }
}
