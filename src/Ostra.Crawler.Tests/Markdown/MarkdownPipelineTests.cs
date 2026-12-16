using FluentAssertions;
using FluentResults;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Ports;
using Xunit;

namespace Ostra.Crawler.Tests.Markdown;

public class MarkdownPipelineTests
{
    private static readonly FetchedDocument Page = new(new Uri("https://example.com/page"), "text/html", "<p>x</p>");

    private sealed class StubConverter(bool supports, Result<string> result) : IDocumentConverter
    {
        public bool Supports(FetchedDocument document) => supports;

        public Result<string> ToMarkdown(FetchedDocument document) => result;
    }

    private sealed class StubCleaner(Func<string, Result<string>> clean) : IContentCleaner
    {
        public List<string> Received { get; } = [];

        public Task<Result<string>> Clean(string markdown, Uri pageUrl, CancellationToken ct)
        {
            Received.Add(markdown);
            return Task.FromResult(clean(markdown));
        }
    }

    [Fact]
    public async Task TheFirstSupportingConverterFeedsTheCleaner()
    {
        var cleaner = new StubCleaner(markdown => Result.Ok(markdown + "!"));
        var pipeline = new MarkdownPipeline(
            [new StubConverter(false, Result.Ok("no")), new StubConverter(true, Result.Ok("yes"))], cleaner);

        var result = await pipeline.Render(Page, default);

        result.Value.Should().Be("yes!");
        cleaner.Received.Should().Equal("yes");
    }

    [Fact]
    public async Task ContentNoConverterSupportsIsUnsupportedAndNeverCleaned()
    {
        var cleaner = new StubCleaner(Result.Ok);
        var pipeline = new MarkdownPipeline([new StubConverter(false, Result.Ok("no"))], cleaner);

        var result = await pipeline.Render(Page with { ContentType = "application/pdf" }, default);

        result.HasError<UnsupportedContentError>().Should().BeTrue();
        cleaner.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task AFailedConversionSkipsTheCleaner()
    {
        var cleaner = new StubCleaner(Result.Ok);
        var pipeline = new MarkdownPipeline([new StubConverter(true, Result.Fail<string>("broken"))], cleaner);

        var result = await pipeline.Render(Page, default);

        result.IsFailed.Should().BeTrue();
        cleaner.Received.Should().BeEmpty();
    }

    [Fact]
    public async Task ACleanerCanSkipAPage()
    {
        var cleaner = new StubCleaner(_ => Result.Fail<string>(new PageSkippedError("boilerplate only")));
        var pipeline = new MarkdownPipeline([new StubConverter(true, Result.Ok("x"))], cleaner);

        var result = await pipeline.Render(Page, default);

        result.HasError<PageSkippedError>().Should().BeTrue();
    }
}
