using FluentAssertions;
using SamoBot.Adapters.Markdown;
using SamoBot.Core.Ports;
using SamoBot.Tests.Fakes;
using Xunit;

namespace SamoBot.Tests.Markdown;

public class MarkdownContentCleanerTests
{
    private static readonly Uri PageUrl = new("https://example.com/page");

    [Fact]
    public async Task HtmlIsConvertedToMarkdown()
    {
        var converter = new FakeMarkdownConverter("# Hi\n");

        var cleaned = await new MarkdownContentCleaner(converter).Clean(new FetchedDocument(PageUrl, "text/html", "<h1>Hi</h1>"), default);

        cleaned.Should().Be(CleanedContent.Of("# Hi\n"));
        converter.Calls.Should().Equal(("<h1>Hi</h1>", PageUrl));
    }

    [Theory]
    [InlineData("text/markdown; charset=utf-8", "# Title\n\n- one\n- two\n")]
    [InlineData("text/x-markdown", "# Title\n")]
    [InlineData("text/plain", "line one\nline two\n")]
    public async Task MarkdownAndTextBodiesAreReturnedUnchanged(string contentType, string body)
    {
        var converter = new FakeMarkdownConverter();

        var cleaned = await new MarkdownContentCleaner(converter).Clean(new FetchedDocument(PageUrl, contentType, body), default);

        cleaned.Markdown.Should().Be(body);
        converter.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("text/plain", "<!doctype html><h1>Hi</h1>")]
    [InlineData(null, "<h1>Hi</h1>")]
    public async Task APlainTextBodyThatIsHtmlAndABodyWithoutATypeAreConverted(string? contentType, string body)
    {
        var converter = new FakeMarkdownConverter();

        await new MarkdownContentCleaner(converter).Clean(new FetchedDocument(PageUrl, contentType, body), default);

        converter.Calls.Should().ContainSingle().Which.Html.Should().Be(body);
    }
}
