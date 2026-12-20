using FluentAssertions;
using Ostra.Crawler.Adapters.Markdown;

namespace Ostra.Crawler.Tests.Markdown;

public class TextNormalizerTests
{
    [Fact]
    public void KeepsAccentedLatinTextIncludingSlovenianLetters() =>
        TextNormalizer.Normalize("čšž ČŠŽ café").Should().Be("čšž ČŠŽ café");

    [Fact]
    public void ComposesDecomposedAccentsIntoPrecomposedLetters() =>
        TextNormalizer.Normalize("cafe\u0301").Should().Be("café");

    [Fact]
    public void LeavesCompatibilityCharactersUnchanged() =>
        TextNormalizer.Normalize("ﬁle").Should().Be("ﬁle");

    [Fact]
    public void LeavesUnaccentedTextUnchanged() =>
        TextNormalizer.Normalize("plain ASCII text").Should().Be("plain ASCII text");

    [Fact]
    public void KeepsMarkdownStructureAndAccentsIntact()
    {
        var markdown = "# Naslov čšž\n\n- café\n- ﬁle\n\n[povezava](https://example.com/path)\n";

        TextNormalizer.Normalize(markdown).Should().Be(
            "# Naslov čšž\n\n- café\n- ﬁle\n\n[povezava](https://example.com/path)\n");
    }
}
