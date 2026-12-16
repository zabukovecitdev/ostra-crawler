using FluentAssertions;
using FluentResults;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SamoBot.Api.Contracts;
using SamoBot.Api.Controllers;
using SamoBot.Core.Content;
using SamoBot.Core.Directives;
using SamoBot.Core.Domain;
using SamoBot.Core.Ports;
using SamoBot.Tests.Fakes;

namespace SamoBot.Tests.Api;

public class PagesControllerTests
{
    private sealed class FakePageReader(
        string? objectName, PagedResult<PageLinkItem>? links = null, PagePolicy? policy = null, string? contentType = "text/html", bool cutAtCrawl = false)
        : IPageReader
    {
        public LinkQuery? LastLinkQuery { get; private set; }

        public Task<PagedResult<PageLinkItem>?> ListLinks(int id, LinkQuery query, CancellationToken ct)
        {
            LastLinkQuery = query;
            return Task.FromResult(links);
        }

        public Task<PagedResult<PageSummary>> ListHostPages(string host, PageQuery query, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<PageDetail?> FindPage(int id, CancellationToken ct) => throw new NotSupportedException();

        public Task<StoredCopy?> FindStoredCopy(int id, CancellationToken ct) =>
            Task.FromResult(objectName is null ? null : new StoredCopy(objectName, new Uri("https://example.com/page"), policy ?? PagePolicy.Default, contentType, cutAtCrawl));
    }

    private static PagesController Controller(
        string? objectName, FakeContentStore store, FakePageReader? reader = null, FakeMarkdownPipeline? pipeline = null) =>
        new(reader ?? new FakePageReader(objectName), store, pipeline ?? new FakeMarkdownPipeline())
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    [Fact]
    public async Task ContentIsServedWithSniffingAndActiveContentDisabled()
    {
        var store = new FakeContentStore();
        store.Put("obj", "<script>alert(1)</script>");
        var controller = Controller("obj", store);

        var result = await controller.GetContent(7, default);

        result.Should().BeOfType<FileContentResult>();
        var headers = controller.Response.Headers;
        headers["X-Content-Type-Options"].ToString().Should().Be("nosniff");
        headers["Content-Security-Policy"].ToString().Should().Be("default-src 'none'; sandbox");
        headers["Content-Disposition"].ToString().Should().StartWith("inline").And.Contain("page-7.txt");
        headers[StoredContent.TruncatedHeader].ToString().Should().Be("false");
        headers[StoredContent.CutAtCrawlHeader].ToString().Should().Be("false");
    }

    [Fact]
    public async Task ContentSaysWhenTheCrawlerCutTheStoredCopy()
    {
        var store = new FakeContentStore();
        store.Put("obj", "<html>");
        var controller = Controller("obj", store, new FakePageReader("obj", cutAtCrawl: true));

        await controller.GetContent(7, default);

        controller.Response.Headers[StoredContent.CutAtCrawlHeader].ToString().Should().Be("true");
    }

    [Fact]
    public async Task ContentOfANoArchivePageIsForbiddenAndNotLoaded()
    {
        var store = new FakeContentStore();
        var reader = new FakePageReader("obj", policy: PagePolicy.Default with { Archive = false });

        var result = await Controller("obj", store, reader).GetContent(7, default);

        var refused = result.Should().BeOfType<ObjectResult>().Subject;
        refused.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        refused.Value.Should().BeOfType<ProblemDetails>().Which.Title.Should().Be(PagesController.NoArchiveMessage);
    }

    [Fact]
    public async Task ContentWithoutAStoredBodyIsNotFound()
    {
        var result = await Controller(null, new FakeContentStore()).GetContent(7, default);

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task MarkdownWithoutAStoredBodyIsNotFound()
    {
        var result = await Controller(null, new FakeContentStore()).GetMarkdown(7, default);

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task MarkdownOfANoArchivePageIsForbiddenAndNotCleaned()
    {
        var pipeline = new FakeMarkdownPipeline();
        var reader = new FakePageReader("obj", policy: PagePolicy.Default with { Archive = false });

        var result = await Controller("obj", new FakeContentStore(), reader, pipeline).GetMarkdown(7, default);

        var refused = result.Should().BeOfType<ObjectResult>().Subject;
        refused.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        refused.Value.Should().BeOfType<ProblemDetails>().Which.Title.Should().Be(PagesController.NoArchiveMessage);
        pipeline.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task MarkdownIsCleanedFromTheStoredHtmlAndServedWithSniffingAndActiveContentDisabled()
    {
        var store = new FakeContentStore();
        store.Put("obj", "<h1>Hi</h1>");
        var pipeline = new FakeMarkdownPipeline(Result.Ok("# Hi\n"));
        var controller = Controller("obj", store, pipeline: pipeline);

        var result = await controller.GetMarkdown(7, default);

        var file = result.Should().BeOfType<FileContentResult>().Subject;
        file.ContentType.Should().Be("text/markdown; charset=utf-8");
        System.Text.Encoding.UTF8.GetString(file.FileContents).Should().Be("# Hi\n");
        pipeline.Calls.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Url = new Uri("https://example.com/page"), Body = "<h1>Hi</h1>" });
        var headers = controller.Response.Headers;
        headers["X-Content-Type-Options"].ToString().Should().Be("nosniff");
        headers["Content-Security-Policy"].ToString().Should().Be("default-src 'none'; sandbox");
        headers["Content-Disposition"].ToString().Should().StartWith("inline").And.Contain("page-7.md");
        headers[StoredContent.TruncatedHeader].ToString().Should().Be("false");
    }

    [Fact]
    public async Task MarkdownOfAnUnsupportedTypeIsUnsupportedMediaType()
    {
        var store = new FakeContentStore();
        store.Put("obj", "%PDF-1.7");
        var failed = Result.Fail<string>(new UnsupportedContentError("application/pdf"));
        var controller = Controller("obj", store, pipeline: new FakeMarkdownPipeline(failed));

        var result = await controller.GetMarkdown(7, default);

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(StatusCodes.Status415UnsupportedMediaType);
    }

    [Fact]
    public async Task MarkdownOfASkippedPageIsUnprocessableWithTheReason()
    {
        var store = new FakeContentStore();
        store.Put("obj", "<h1>Hi</h1>");
        var failed = Result.Fail<string>(new PageSkippedError("boilerplate only"));
        var controller = Controller("obj", store, pipeline: new FakeMarkdownPipeline(failed));

        var result = await controller.GetMarkdown(7, default);

        var refused = result.Should().BeOfType<ObjectResult>().Subject;
        refused.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        refused.Value.Should().BeOfType<ProblemDetails>().Which.Detail.Should().Be("boilerplate only");
    }

    [Fact]
    public async Task MarkdownOfAnOversizedBodyCleansTheCappedHtmlAndSaysSo()
    {
        var store = new FakeContentStore();
        store.Put("obj", new string('a', StoredContent.MaxBytes + 10));
        var pipeline = new FakeMarkdownPipeline();
        var controller = Controller("obj", store, pipeline: pipeline);

        await controller.GetMarkdown(7, default);

        controller.Response.Headers[StoredContent.TruncatedHeader].ToString().Should().Be("true");
        pipeline.Calls.Single().Body.Length.Should().Be(StoredContent.MaxBytes);
    }

    [Theory]
    [InlineData("sideways", 50, 0)]
    [InlineData("", 50, 0)]
    [InlineData("out", 50, -1)]
    [InlineData("in", 50, 100_001)]
    public async Task LinksWithABadQueryAreRejected(string direction, int limit, int offset)
    {
        var result = await Controller(null, new FakeContentStore()).GetLinks(7, direction, limit, offset, default);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task LinksOfAnUnknownPageAreNotFound()
    {
        var result = await Controller(null, new FakeContentStore()).GetLinks(7, "out", 50, 0, default);

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task LinksAreReturnedWithTheParsedQuery()
    {
        var page = new PagedResult<PageLinkItem>(1, [new PageLinkItem("https://a.example/", "A", true, false, 3, 200)]);
        var reader = new FakePageReader(null, page);

        var result = await Controller(null, new FakeContentStore(), reader).GetLinks(7, "IN", 500, 10, default);

        result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(page);
        reader.LastLinkQuery.Should().Be(new LinkQuery(LinkDirection.In, 200, 10));
    }
}
