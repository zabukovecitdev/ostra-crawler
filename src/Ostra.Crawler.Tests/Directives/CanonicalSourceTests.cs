using FluentAssertions;
using Ostra.Crawler.Core.Directives.Canonical;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Directives;

public class CanonicalSourceTests
{
    [Theory]
    [InlineData("</main>; rel=\"canonical\"", "https://a.example/main")]
    [InlineData("<https://b.example/p>; rel=canonical", "https://b.example/p")]
    [InlineData("</a>; rel=\"alternate\", </main>; rel=\"preload canonical\"", "https://a.example/main")]
    [InlineData("</a>; rel=\"alternate\"", null)]
    [InlineData("<javascript:x>; rel=canonical", null)]
    public void TheLinkHeaderNamesACanonical(string header, string? expected)
    {
        var page = TestDirectives.Context(new ParsedPage { BaseHref = "https://cdn.example/" }, headers: TestDirectives.Header("Link", header));

        new LinkHeaderCanonicalSource().Find(page)?.AbsoluteUri.Should().Be(expected);
        if (expected is null)
        {
            new LinkHeaderCanonicalSource().Find(page).Should().BeNull();
        }
    }

    [Fact]
    public void TheHtmlCanonicalWinsOverTheLinkHeader()
    {
        var page = new ParsedPage { Canonical = "/from-html" };

        var context = TestDirectives.Context(page, headers: TestDirectives.Header("Link", "</from-header>; rel=canonical"));

        context.Canonical!.AbsoluteUri.Should().Be("https://a.example/from-html");
    }

    [Fact]
    public void TheHtmlCanonicalResolvesAgainstTheBaseHref() =>
        new HtmlCanonicalSource().Find(TestDirectives.Context(new ParsedPage { BaseHref = "/docs/", Canonical = "main" }))!
            .AbsoluteUri.Should().Be("https://a.example/docs/main");
}
