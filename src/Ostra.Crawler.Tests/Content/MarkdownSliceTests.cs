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

    [Fact]
    public void ADocumentOfExactlyMaxCharsIsReturnedWhole()
    {
        var slice = MarkdownSlice.Cut("abcde", 0, 5);

        (slice.Text, slice.NextOffset).Should().Be(("abcde", null));
    }

    [Fact]
    public void ABlockBoundaryIsPreferredToALaterLineBreak()
    {
        var markdown = "Para one.\n\nline a\nline b\nline c that is long enough\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 30);

        slice.Text.Should().Be("Para one.\n\n");
    }

    [Fact]
    public void AParagraphAfterAClosedCodeBlockIsABoundaryAgain()
    {
        var markdown = "```\ncode\n```\n\nAfter fence.\nmore\nmore text that runs past the limit\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 30);

        slice.Text.Should().Be("```\ncode\n```\n\n");
    }

    [Fact]
    public void ABlockStartingExactlyAtTheLimitIsUsed()
    {
        var slice = MarkdownSlice.Cut("One.\n\nTwo.\n\nThree is longer text", 0, 12);

        slice.Text.Should().Be("One.\n\nTwo.\n\n");
    }

    [Fact]
    public void ASliceThatStartsAtAHeadingIsNeverEmpty()
    {
        var markdown = "Intro.\n\n# Heading followed by one very long line of text\n";

        var slice = MarkdownSlice.Cut(markdown, 8, 10);

        (slice.Text, slice.NextOffset).Should().Be(("# Heading ", 18));
    }

    [Fact]
    public void WithoutBlocksItCutsAfterTheLastLineBreakInTheWindow()
    {
        var slice = MarkdownSlice.Cut("line one\nline two\nline three is long", 0, 20);

        (slice.Text, slice.NextOffset).Should().Be(("line one\nline two\n", 18));
    }

    [Fact]
    public void ALineBreakJustPastTheLimitIsNotIncluded()
    {
        var slice = MarkdownSlice.Cut("aaaaa\nbbbb", 0, 5);

        slice.Text.Should().Be("aaaaa");
    }

    [Fact]
    public void ALineBreakBeforeTheOffsetIsNotUsed()
    {
        var slice = MarkdownSlice.Cut("ab\ncdefghijklmnop", 4, 5);

        (slice.Text, slice.NextOffset).Should().Be(("defgh", 9));
    }

    [Fact]
    public void ACharacterOutsideTheBasicPlaneIsNotSplit()
    {
        var slice = MarkdownSlice.Cut("aaaa\U0001F600bbbb", 0, 5);

        (slice.Text, slice.NextOffset).Should().Be(("aaaa", 4));
    }

    [Fact]
    public void ALeadingBlankLineDoesNotHideTheBlocksAfterIt()
    {
        var slice = MarkdownSlice.Cut("\nPara.\n\nMore text\nline two\nline three long", 0, 25);

        slice.Text.Should().Be("\nPara.\n\n");
    }

    [Fact]
    public void AShorterFenceInsideALongerOneDoesNotCloseIt()
    {
        var markdown = "````\ncode\n```\n\nstill code\n````\n\nAfter the block, a long paragraph.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 40);

        slice.Text.Should().Be("````\ncode\n```\n\nstill code\n````\n\n");
    }

    [Fact]
    public void AFenceOfTheOtherMarkerDoesNotCloseTheBlock()
    {
        var markdown = "```\n~~~\n\nstill code\n```\n\nAfter the block, a long paragraph.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 30);

        slice.Text.Should().Be("```\n~~~\n\nstill code\n```\n\n");
    }

    [Fact]
    public void AClosingFenceWithTextAfterItIsNotAClose()
    {
        var markdown = "```\ncode\n``` not a close\n\nstill code\n```\n\nAfter the block.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 45);

        slice.Text.Should().Be("```\ncode\n``` not a close\n\nstill code\n```\n\n");
    }

    [Fact]
    public void ASliceThatStartsInsideACodeBlockKnowsItIsInside()
    {
        var markdown = "Intro.\n\n```\nline 1\nline 2\n\n# comment in code\nmore code\n```\n\nAfter the block.\n";
        var offset = markdown.IndexOf("line 2", StringComparison.Ordinal);
        var limit = markdown.IndexOf("more code", StringComparison.Ordinal) + 4;

        var slice = MarkdownSlice.Cut(markdown, offset, limit - offset);

        slice.Text.Should().Be("line 2\n\n# comment in code\n");
    }

    [Fact]
    public void AFenceRightAfterAParagraphIsStillACutPoint()
    {
        var markdown = "Some text\n```\ncode line one\n\ncode line two\ncode line three\n```\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 40);

        slice.Text.Should().Be("Some text\n");
    }

    [Fact]
    public void AnIndentedFenceInsideAListItemIsTracked()
    {
        var markdown = "Intro.\n\n1. Step one:\n\n    ```\n    code\n\n    more code\n    ```\n\nAfter the list, long text.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 50);

        slice.Text.Should().Be("Intro.\n\n1. Step one:\n\n");
    }

    [Fact]
    public void AFenceIndentedUpToThreeSpacesStillCounts()
    {
        var markdown = "Intro.\n\n   ```\ncode\n\nmore code\n   ```\n\nAfter the block, long text.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 30);

        slice.Text.Should().Be("Intro.\n\n");
    }

    [Fact]
    public void ABacktickLineWithABacktickInItsInfoStringIsNotAFence()
    {
        var markdown = "``` not `a` fence\n\nText.\n\n```\ncode\n\nmore code\n```\n\nAfter the block, long text.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 45);

        slice.Text.Should().Be("``` not `a` fence\n\nText.\n\n");
    }

    [Fact]
    public void ATildeFenceMayHaveBackticksInItsInfoString()
    {
        var markdown = "Intro.\n\n~~~ a`b\ncode\n\nmore code\n~~~\n\nAfter the block, long text.\n";

        var slice = MarkdownSlice.Cut(markdown, 0, 35);

        slice.Text.Should().Be("Intro.\n\n");
    }
}
