using FluentAssertions;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Directives;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Content;

public class CrawlContentServiceTests
{
    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly FakeContentStore _store = new();
    private readonly FakeMarkdownPipeline _pipeline = new();
    private readonly FakePageReader _reader = new();
    private readonly Guid _token;

    private readonly CrawlJob _finished = new() { Id = 6, Token = Guid.NewGuid(), SeedUrls = ["https://a.example/"], AllowedHosts = ["a.example"] };

    public CrawlContentServiceTests()
    {
        _finished.Complete(TestData.Now);
        _jobs.Add(_finished);
        var job = TestJobs.From(new CrawlSettings(), CrawlJobStatus.Running);
        _jobs.Add(job);
        _token = job.Token;
    }

    private CrawlContentService Service() => new(_jobs, _reader, _store, _pipeline);

    private void AddPage(int id, string html, PagePolicy? policy = null, string? contentType = "text/html", bool parsed = true)
    {
        _store.Put($"obj-{id}", html);
        _reader.Stored.Add(new StoredPage(id, new StoredCopy($"obj-{id}", new Uri($"https://a.example/{id}"), policy ?? PagePolicy.Default, contentType, false), TestData.Now, parsed));
    }

    [Fact]
    public async Task RendersStoredPagesFromARealPageFixture()
    {
        AddPage(1, PageFixtures.Read("article-with-scripts.html"));

        var page = (await Service().Read(_token, 0, 10, default)).Value;

        page.Items.Should().ContainSingle().Which.Markdown.Should().Be("# Cleaned\n");
        _pipeline.Calls.Single().Body.Should().Contain("<script");
        _pipeline.Calls.Single().ContentType.Should().Be("text/html");
        (page.HasMore, page.NextCursor).Should().Be((false, 1));
    }

    [Fact]
    public async Task PagesThatForbidArchivingAreSkippedWithAReason()
    {
        AddPage(1, "<p>x</p>", new PagePolicy { Archive = false });

        var page = (await Service().Read(_token, 0, 10, default)).Value;

        page.Items.Should().BeEmpty();
        page.Skipped.Should().ContainSingle().Which.PageId.Should().Be(1);
        _pipeline.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task APageThatIsNotParsedYetIsSkippedBecauseItsPolicyIsUnknown()
    {
        AddPage(1, "<p>secret</p>", parsed: false);

        var page = (await Service().Read(_token, 0, 10, default)).Value;

        page.Items.Should().BeEmpty();
        page.Skipped.Should().ContainSingle().Which.Reason.Should().Contain("not-parsed-yet");
        _pipeline.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task PagingReturnsTheCursorAndSignalsMore()
    {
        AddPage(1, "<p>a</p>");
        AddPage(2, "<p>b</p>");
        AddPage(3, "<p>c</p>");

        var first = (await Service().Read(_token, 0, 2, default)).Value;
        var second = (await Service().Read(_token, first.NextCursor, 2, default)).Value;

        (first.Items.Count, first.HasMore, first.NextCursor).Should().Be((2, true, 2));
        (second.Items.Count, second.HasMore).Should().Be((1, false));
    }

    [Fact]
    public async Task TheCursorStopsBeforeAPageThatIsNotParsedSoItIsReturnedLater()
    {
        AddPage(1, "<p>a</p>");
        AddPage(2, "<p>b</p>", parsed: false);
        AddPage(3, "<p>c</p>");

        var first = (await Service().Read(_token, 0, 10, default)).Value;
        _reader.Stored[1] = _reader.Stored[1] with { Parsed = true };
        var second = (await Service().Read(_token, first.NextCursor, 10, default)).Value;

        (first.Items.Count, first.NextCursor, first.HasMore).Should().Be((1, 1, true));
        first.Skipped.Should().ContainSingle().Which.PageId.Should().Be(2);
        second.Items.Select(item => item.PageId).Should().Equal(2, 3);
    }

    [Fact]
    public async Task OnceTheCrawlIsOverAPageThatNeverParsedNoLongerBlocksTheRest()
    {
        AddPage(1, "<p>a</p>", parsed: false);
        AddPage(2, "<p>b</p>");

        var page = (await Service().Read(_finished.Token, 0, 10, default)).Value;

        page.Items.Select(item => item.PageId).Should().Equal(2);
        page.Skipped.Should().ContainSingle().Which.Reason.Should().Contain("not-parsed-yet");
        (page.NextCursor, page.HasMore).Should().Be((2, false));
    }

    [Fact]
    public async Task ACancelledCrawlStillHoldsTheCursorBecauseItsLastPageMayYetBeParsed()
    {
        var cancelled = new CrawlJob { Id = 7, Token = Guid.NewGuid(), SeedUrls = ["https://a.example/"], AllowedHosts = ["a.example"] };
        cancelled.Cancel(TestData.Now);
        _jobs.Add(cancelled);
        AddPage(1, "<p>a</p>", parsed: false);
        AddPage(2, "<p>b</p>");

        var page = (await Service().Read(cancelled.Token, 0, 10, default)).Value;

        (page.Items.Count, page.NextCursor, page.HasMore).Should().Be((0, 0, true));
    }

    [Fact]
    public async Task ThereIsNoMoreWhenExactlyTheLimitIsLeft()
    {
        AddPage(1, "<p>a</p>");
        AddPage(2, "<p>b</p>");

        var page = (await Service().Read(_token, 0, 2, default)).Value;

        (page.Items.Count, page.HasMore, page.NextCursor).Should().Be((2, false, 2));
    }

    [Fact]
    public async Task AnEmptyPageKeepsTheCursorWhereItWas()
    {
        var page = (await Service().Read(_token, 7, 10, default)).Value;

        (page.Items.Count, page.HasMore, page.NextCursor).Should().Be((0, false, 7));
    }

    [Fact]
    public async Task AMissingContentTypeIsPassedOnAsEmpty()
    {
        AddPage(1, "<p>a</p>", contentType: null);

        await Service().Read(_token, 0, 10, default);

        _pipeline.Calls.Single().ContentType.Should().BeEmpty();
    }

    [Fact]
    public async Task APageTheConverterRejectsIsSkippedWithTheConvertersReason()
    {
        AddPage(1, "%PDF", contentType: "application/pdf");
        var service = new CrawlContentService(_jobs, _reader, _store, new FakeMarkdownPipeline(FluentResults.Result.Fail<string>(new UnsupportedContentError("application/pdf"))));

        var page = (await service.Read(_token, 0, 10, default)).Value;

        page.Items.Should().BeEmpty();
        page.Skipped.Should().ContainSingle().Which.Reason.Should().Be("No converter handles content of type 'application/pdf'.");
    }

    [Fact]
    public async Task ANoarchivePageSaysWhyItIsSkipped()
    {
        AddPage(1, "<p>x</p>", new PagePolicy { Archive = false });

        var page = (await Service().Read(_token, 0, 10, default)).Value;

        page.Skipped.Single().Reason.Should().Be("The site asked crawlers not to show a stored copy of this page (noarchive).");
    }

    [Fact]
    public async Task AnUnknownTokenIsNotFound()
    {
        var result = await Service().Read(Guid.NewGuid(), 0, 10, default);

        result.IsFailed.Should().BeTrue();
    }
}
