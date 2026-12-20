using FluentAssertions;
using Ostra.Crawler.Adapters.Markdown;

namespace Ostra.Crawler.Tests.Markdown;

public class TextNormalizerTests
{
    [Fact]
    public void RemovesAccentsFromLatinTextIncludingSlovenianLetters() =>
        TextNormalizer.Normalize("čšž ČŠŽ café").Should().Be("csz CSZ cafe");

    [Fact]
    public void RemovesDecomposedCombiningMarks() =>
        TextNormalizer.Normalize("cafe\u0301").Should().Be("cafe");

    [Fact]
    public void ExpandsCompatibilityCharacters() =>
        TextNormalizer.Normalize("ﬁle").Should().Be("file");

    [Fact]
    public void LeavesUnaccentedTextUnchanged() =>
        TextNormalizer.Normalize("plain ASCII text").Should().Be("plain ASCII text");

    [Fact]
    public void KeepsMarkdownStructureIntact()
    {
        var markdown = "# Naslov čšž\n\n- café\n- ﬁle\n\n[povezava](https://example.com/path)\n";

        TextNormalizer.Normalize(markdown).Should().Be(
            "# Naslov csz\n\n- cafe\n- file\n\n[povezava](https://example.com/path)\n");
    }
}
