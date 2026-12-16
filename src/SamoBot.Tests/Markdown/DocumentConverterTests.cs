using FluentAssertions;
using SamoBot.Adapters.Markdown;
using SamoBot.Core.Ports;
using SamoBot.Tests.Fakes;
using Xunit;

namespace SamoBot.Tests.Markdown;

public class DocumentConverterTests
{
    private static readonly Uri PageUrl = new("https://example.com/page");

    private static FetchedDocument Document(string contentType, string body) => new(PageUrl, contentType, body);

    [Theory]
    [InlineData("text/html; charset=utf-8", "<h1>Hi</h1>")]
    [InlineData("application/xhtml+xml", "<h1>Hi</h1>")]
    [InlineData("", "<h1>Hi</h1>")]
    [InlineData("text/plain", "<!doctype html><h1>Hi</h1>")]
    public void HtmlIsConvertedByTheMarkdownConverter(string contentType, string body)
    {
        var inner = new FakeMarkdownConverter("# Hi\n");
        var converter = new HtmlDocumentConverter(inner);
        var document = Document(contentType, body);

        converter.Supports(document).Should().BeTrue();
        converter.ToMarkdown(document).Value.Should().Be("# Hi\n");
        inner.Calls.Should().Equal((body, PageUrl));
    }

    [Theory]
    [InlineData("text/markdown; charset=utf-8", "# Title\n")]
    [InlineData("text/x-markdown", "# Title\n")]
    [InlineData("text/plain", "line one\nline two\n")]
    public void MarkdownAndTextAreReturnedUnchanged(string contentType, string body)
    {
        var converter = new TextDocumentConverter();
        var document = Document(contentType, body);

        converter.Supports(document).Should().BeTrue();
        converter.ToMarkdown(document).Value.Should().Be(body);
        new HtmlDocumentConverter(new FakeMarkdownConverter()).Supports(document).Should().BeFalse();
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("image/png")]
    public void PdfAndImagesAreNotHandledByTheBuiltInConverters(string contentType)
    {
        var document = Document(contentType, "binary");

        new HtmlDocumentConverter(new FakeMarkdownConverter()).Supports(document).Should().BeFalse();
        new TextDocumentConverter().Supports(document).Should().BeFalse();
    }
}
