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

    public CrawlContentServiceTests()
    {
        var job = TestJobs.From(new CrawlSettings());
        _jobs.Add(job);
        _token = job.Token;
    }

    private CrawlContentService Service() => new(_jobs, _reader, _store, _pipeline);

    private void AddPage(int id, string html, PagePolicy? policy = null, string contentType = "text/html", bool parsed = true)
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
    public async Task AnUnknownTokenIsNotFound()
    {
        var result = await Service().Read(Guid.NewGuid(), 0, 10, default);

        result.IsFailed.Should().BeTrue();
    }
}
