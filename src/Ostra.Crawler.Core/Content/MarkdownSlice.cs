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
        Fence? fence = null;
        var previousBlank = false;
        for (var lineStart = 0; lineStart <= limit;)
        {
            var next = NextLine(markdown, lineStart);
            var line = markdown.AsSpan(lineStart, next - lineStart).TrimEnd();
            best = fence is null && lineStart > start && (StartsBlock(line, previousBlank) || Fence.Opens(line)) ? lineStart : best;
            fence = Fence.After(fence, line);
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
}

internal readonly record struct Fence(char Marker, int Length)
{
    private const int MinLength = 3;

    private const int MaxIndent = 3;

    public static bool Opens(ReadOnlySpan<char> line) => Run(Unindent(line)) >= MinLength;

    public static Fence? After(Fence? open, ReadOnlySpan<char> line)
    {
        var trimmed = Unindent(line);
        var run = Run(trimmed);
        if (run < MinLength)
        {
            return open;
        }

        if (open is not { } current)
        {
            return new Fence(trimmed[0], run);
        }

        return Closes(current, trimmed, run) ? null : open;
    }

    private static bool Closes(Fence open, ReadOnlySpan<char> trimmed, int run) =>
        trimmed[0] == open.Marker && run >= open.Length && trimmed[run..].IsWhiteSpace();

    private static ReadOnlySpan<char> Unindent(ReadOnlySpan<char> line)
    {
        var indent = line.Length - line.TrimStart(' ').Length;
        return indent <= MaxIndent ? line[indent..] : ReadOnlySpan<char>.Empty;
    }

    private static int Run(ReadOnlySpan<char> trimmed)
    {
        if (trimmed.IsEmpty || trimmed[0] is not ('`' or '~'))
        {
            return 0;
        }

        return trimmed.Length - trimmed.TrimStart(trimmed[0]).Length;
    }
}
