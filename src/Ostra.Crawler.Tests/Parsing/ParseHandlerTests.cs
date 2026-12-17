using FluentAssertions;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Parsing;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Parsing;

public class ParseHandlerTests
{
    private static readonly FetchToParse Fetch = TestDirectives.Fetch("https://a.example/x", depth: 0) with { Settings = new CrawlSettings { MaxDepth = 5 } };

    private static ParsedPage Page(params MetaTag[] meta) => new()
    {
        Title = "T",
        MetaTags = meta
    };

    private static (FakeParseBacklog Queue, ParsePageHandler Handler) Build(ParsedPage page, FetchToParse? fetch = null)
    {
        var store = new FakeContentStore();
        store.Put("page-1", "<html></html>");
        var queue = new FakeParseBacklog(fetch ?? Fetch);
        var handler = new ParsePageHandler(
            store, new FakePageParser(page), queue, TestDirectives.Contexts, TestDirectives.Policies);
        return (queue, handler);
    }

    private static async Task<CompletedParse> Run(ParsedPage page, FetchToParse? fetch = null)
    {
        var (queue, handler) = Build(page, fetch);
        await handler.Handle(fetch ?? Fetch, default);
        return queue.Completed.Should().ContainSingle().Subject;
    }

    [Fact]
    public async Task HandleStoresTheParsedPageWithItsPolicyAndQueuesNothingElse()
    {
        var completed = await Run(Page());

        completed.Page.Title.Should().Be("T");
        completed.Policy.Index.Should().BeTrue();
    }

    [Fact]
    public async Task ACanonicalThatNamesAnotherPageKeepsThisPageOutOfTheIndex()
    {
        var completed = await Run(new ParsedPage { Canonical = "/main?utm_source=x" });

        completed.Page.Canonical.Should().Be("https://a.example/main");
        completed.Policy.Index.Should().BeFalse();
    }

    [Fact]
    public async Task ACanonicalThatCannotBeResolvedIsDropped()
    {
        var completed = await Run(new ParsedPage { Canonical = "mailto:someone@a.example" });

        completed.Page.Canonical.Should().BeEmpty();
    }

    [Fact]
    public async Task AParsedPageWithoutMetadataHasEmptyFields()
    {
        var completed = await Run(new ParsedPage());

        var page = completed.Page;
        new[] { page.Title, page.Description, page.Keywords, page.Author, page.Language, page.Canonical, page.BodyText, page.BaseHref }
            .Should().OnlyContain(value => value == string.Empty);
        new[] { new ParsedImage().Src, new ParsedImage().Alt, new ParsedImage().Title, new ParsedImage().Width, new ParsedImage().Height }
            .Should().OnlyContain(value => value == string.Empty);
    }

    [Fact]
    public async Task ACanonicalThatNamesThePageItselfChangesNothing()
    {
        var completed = await Run(new ParsedPage { Canonical = "https://A.example/x#top" });

        completed.Page.Canonical.Should().Be("https://a.example/x");
        completed.Policy.Index.Should().BeTrue();
    }

    [Fact]
    public async Task ACanonicalFromTheLinkHeaderIsUsedWhenTheHtmlNamesNone()
    {
        var fetch = Fetch with { ResponseHeaders = TestDirectives.Header("Link", "</print>; rel=\"alternate\", </main>; rel=\"canonical\"") };

        var completed = await Run(new ParsedPage(), fetch);

        completed.Page.Canonical.Should().Be("https://a.example/main");
        completed.Policy.Index.Should().BeFalse();
    }

    [Fact]
    public async Task TheDirectivesThatAppliedAreKeptForDisplay()
    {
        var fetch = Fetch with { ResponseHeaders = TestDirectives.Header("X-Robots-Tag", "noarchive") };

        var completed = await Run(Page(new MetaTag("robots", "noindex")), fetch);

        completed.Policy.Directives.Should().Equal("noindex (meta robots)", "noarchive (X-Robots-Tag)");
    }

    [Fact]
    public async Task HandleBatchClaimsTenFetchesWithFiveMinuteLease()
    {
        var (queue, pageHandler) = Build(Page());

        var count = await new ParseBatchHandler(queue, pageHandler).HandleBatch(default);

        count.Should().Be(1);
        queue.LastClaim.Should().Be((10, TimeSpan.FromMinutes(5)));
        queue.Completed.Should().HaveCount(1);
    }
}
