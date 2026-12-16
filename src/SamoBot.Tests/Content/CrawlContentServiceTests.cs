using FluentAssertions;
using SamoBot.Core.Content;
using SamoBot.Core.Directives;
using SamoBot.Core.Domain;
using SamoBot.Core.Ports;
using SamoBot.Tests.Fakes;

namespace SamoBot.Tests.Content;

public class CrawlContentServiceTests
{
    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly FakeContentStore _store = new();
    private readonly FakeMarkdownPipeline _pipeline = new();
    private readonly List<StoredPage> _pages = [];
    private readonly Guid _token;

    public CrawlContentServiceTests()
    {
        var job = TestJobs.From(new CrawlSettings());
        _jobs.Add(job);
        _token = job.Token;
    }

    private CrawlContentService Service() => new(_jobs, new StubPages(_pages), _store, _pipeline);

    private void AddPage(int id, string html, PagePolicy? policy = null, string contentType = "text/html")
    {
        _store.Put($"obj-{id}", html);
        _pages.Add(new StoredPage(id, new StoredCopy($"obj-{id}", new Uri($"https://a.example/{id}"), policy ?? PagePolicy.Default, contentType, false), TestData.Now));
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

    private sealed class StubPages(List<StoredPage> pages) : IPageReader
    {
        public Task<IReadOnlyList<StoredPage>> ListStoredPages(int crawlJobId, int afterPageId, int limit, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StoredPage>>(pages.Where(page => page.PageId > afterPageId).Take(limit).ToList());

        public Task<PagedResult<PageSummary>> ListHostPages(string host, PageQuery query, CancellationToken ct) => throw new NotSupportedException();

        public Task<FluentResults.Result<PageDetail>> FindPage(int id, CancellationToken ct) => throw new NotSupportedException();

        public Task<FluentResults.Result<PagedResult<PageLinkItem>>> ListLinks(int id, LinkQuery query, CancellationToken ct) => throw new NotSupportedException();

        public Task<FluentResults.Result<StoredCopy>> FindStoredCopy(int id, CancellationToken ct) => throw new NotSupportedException();
    }
}
