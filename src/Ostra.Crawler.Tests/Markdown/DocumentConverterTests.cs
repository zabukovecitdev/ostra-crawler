using FluentAssertions;
using Ostra.Crawler.Adapters.Markdown;
using Ostra.Crawler.Core.Ports;
using Ostra.Crawler.Tests.Fakes;
using Xunit;

namespace Ostra.Crawler.Tests.Markdown;

public class DocumentConverterTests
{
    private static readonly Uri PageUrl = new("https://example.com/releases");

    private static readonly HtmlDocumentConverter Html = new(new ReverseMarkdownConverter());

    private static FetchedDocument Document(string contentType, string body) => new(PageUrl, contentType, body);

    [Fact]
    public void AnHtmlPageKeepsItsContentAndLosesScriptsStylesAndTrackers()
    {
        var document = Document("text/html; charset=utf-8", PageFixtures.Read("article-with-scripts.html"));

        var markdown = Html.ToMarkdown(document).Value;

        markdown.Should().Contain("# Release notes").And.Contain("**2.0**").And.Contain("[the changelog](https://example.com/changelog)");
        markdown.Should().NotContainAny("SCRIPT-LEAK", "STYLE-LEAK", "JSON-LD-LEAK", "COMMENT-LEAK", "NOSCRIPT-LEAK", "BASE64-LEAK", "IFRAME-LEAK", "BUTTON-TEXT");
        markdown.Should().NotContainAny("javascript:", "onclick", "<script", "<style", "base64");
    }

    [Fact]
    public void AMalformedPageStillConvertsWithoutLeakingItsScript()
    {
        var document = Document("text/html", PageFixtures.Read("malformed-page.html"));

        var markdown = Html.ToMarkdown(document).Value;

        markdown.Should().Contain("First paragraph").And.Contain("Second paragraph").And.Contain("cell two").And.Contain("Last paragraph");
        markdown.Should().NotContain("MALFORMED-SCRIPT-LEAK");
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("")]
    public void HtmlServedWithTheWrongOrNoContentTypeIsStillConverted(string contentType)
    {
        var document = Document(contentType, PageFixtures.Read("article-with-scripts.html"));

        Html.Supports(document).Should().BeTrue();
        new TextDocumentConverter().Supports(document).Should().Be(contentType == "text/plain");
    }

    [Theory]
    [InlineData("text/markdown; charset=utf-8", "# Title\n\n- one\n- two\n")]
    [InlineData("text/plain", "line one\nline two\n")]
    public void MarkdownAndTextAreReturnedUnchanged(string contentType, string body)
    {
        var converter = new TextDocumentConverter();
        var document = Document(contentType, body);

        converter.Supports(document).Should().BeTrue();
        converter.ToMarkdown(document).Value.Should().Be(body);
        Html.Supports(document).Should().BeFalse();
    }
}
