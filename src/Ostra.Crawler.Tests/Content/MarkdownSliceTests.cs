using FluentAssertions;
using Ostra.Crawler.Core.Content;

namespace Ostra.Crawler.Tests.Content;

public class MarkdownSliceTests
{
    [Fact]
    public void AShortDocumentIsReturnedWholeWithNoNextOffset()
    {
        var slice = MarkdownSlice.Cut("# Title\n\nBody.\n", 0, 1000);

        (slice.Text, slice.TotalChars, slice.NextOffset).Should().Be(("# Title\n\nBody.\n", 15, null));
    }

    [Fact]
    public void AnEmptyDocumentIsAnEmptySlice()
    {
        var slice = MarkdownSlice.Cut(string.Empty, 0, 1000);

        (slice.Text, slice.TotalChars, slice.NextOffset).Should().Be((string.Empty, 0, null));
    }

    [Fact]
    public void ALongDocumentIsCutAtTheLastParagraphBeforeTheLimit()
    {
        var markdown = "First paragraph.\n\nSecond paragraph.\n\nThird paragraph that is long.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 40);

        slice.Text.Should().Be("First paragraph.\n\nSecond paragraph.\n\n");
        slice.NextOffset.Should().Be(slice.Text.Length);
    }

    [Fact]
    public void AHeadingStartsABlockEvenWithoutABlankLineBeforeIt()
    {
        var markdown = "Intro line\n## Section\nMore text that goes on and on.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 30);

        slice.Text.Should().Be("Intro line\n");
    }

    [Fact]
    public void AFencedCodeBlockIsNeverSplitAtItsBlankLines()
    {
        var markdown = "Text.\n\n```\ncode\n\n# not a heading\nmore code\n```\n\nAfter.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 40);

        slice.Text.Should().Be("Text.\n\n");
    }

    [Fact]
    public void ReadingOnFromNextOffsetCoversTheWholeDocumentWithoutGapsOrOverlap()
    {
        var markdown = string.Join("\n\n", Enumerable.Range(1, 50).Select(i => $"Paragraph number {i} with some words."));
        var parts = new List<string>();
        int? offset = 0;

        while (offset is { } next)
        {
            var slice = MarkdownSlice.Cut(markdown, next, 120);
            parts.Add(slice.Text);
            offset = slice.NextOffset;
        }

        string.Concat(parts).Should().Be(markdown);
        parts.Should().HaveCountGreaterThan(5).And.OnlyContain(part => part.Length <= 120);
    }

    [Fact]
    public void ALongLineWithNoBoundaryIsCutAtTheLimit()
    {
        var markdown = new string('a', 300);

        var slice = MarkdownSlice.Cut(markdown, 0, 100);

        (slice.Text.Length, slice.NextOffset).Should().Be((100, 100));
    }

    [Fact]
    public void AnOffsetPastTheEndIsAnEmptySliceAtTheEnd()
    {
        var slice = MarkdownSlice.Cut("abc", 10, 100);

        (slice.Text, slice.TotalChars, slice.NextOffset).Should().Be((string.Empty, 3, null));
    }
}
