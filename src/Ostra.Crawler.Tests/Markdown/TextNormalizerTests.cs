using FluentAssertions;
using Ostra.Crawler.Adapters.Markdown;

namespace Ostra.Crawler.Tests.Markdown;

public class TextNormalizerTests
{
    private static string Normalize(string text) => TextNormalizer.Of(text)
        .ConvertWindowsLineEndings()
        .TrimTrailingWhitespaceOnEachLine()
        .RemoveEmptyLinkImageOrBulletLines()
        .CollapseExtraBlankLines()
        .TrimAndEndWithSingleNewline()
        .ApplyNfc()
        .Build();

    private static string ApplyNfc(string text) => TextNormalizer.Of(text).ApplyNfc().Build();

    [Fact]
    public void ConvertsWindowsLineEndings() =>
        Normalize("a\r\nb").Should().Be("a\nb\n");

    [Fact]
    public void TrimsTrailingWhitespaceOfEachLine() =>
        Normalize("a  \n\tb \t\n").Should().Be("a\n\tb\n");

    [Fact]
    public void CollapsesThreeOrMoreNewlinesToOneBlankLine() =>
        Normalize("a\n\n\n\n\nb").Should().Be("a\n\nb\n");

    [Fact]
    public void RemovesLinesThatHoldOnlyAnEmptyLinkImageOrBullet() =>
        Normalize("a\n[]()\n![]()\n-\nb").Should().Be("a\nb\n");

    [Fact]
    public void KeepsLinesThatHaveContent() =>
        Normalize("- item\n[x](https://a.example/)").Should().Be("- item\n[x](https://a.example/)\n");

    [Fact]
    public void TrimsTheResultAndEndsWithExactlyOneNewline() =>
        Normalize("\n\n  a\n\n\n").Should().Be("a\n");

    [Theory]
    [InlineData("")]
    [InlineData("  \n \n")]
    [InlineData("[]()\n-")]
    public void ReturnsAnEmptyStringWhenNothingIsLeft(string markdown) =>
        Normalize(markdown).Should().BeEmpty();

    [Fact]
    public void KeepsAccentedLatinTextIncludingSlovenianLetters() =>
        ApplyNfc("čšž ČŠŽ café").Should().Be("čšž ČŠŽ café");

    [Fact]
    public void ComposesDecomposedAccentsIntoPrecomposedLetters() =>
        ApplyNfc("cafe\u0301").Should().Be("café");

    [Fact]
    public void LeavesCompatibilityCharactersUnchanged() =>
        ApplyNfc("ﬁle").Should().Be("ﬁle");

    [Fact]
    public void LeavesUnaccentedTextUnchanged() =>
        ApplyNfc("plain ASCII text").Should().Be("plain ASCII text");

    [Fact]
    public void KeepsMarkdownStructureAndAccentsIntact()
    {
        var markdown = "# Naslov čšž\n\n- café\n- ﬁle\n\n[povezava](https://example.com/path)\n";

        Normalize(markdown).Should().Be(
            "# Naslov čšž\n\n- café\n- ﬁle\n\n[povezava](https://example.com/path)\n");
    }
}
