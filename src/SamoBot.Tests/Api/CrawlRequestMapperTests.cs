using FluentAssertions;
using SamoBot.Api.Contracts;
using SamoBot.Core.Domain;

namespace SamoBot.Tests.Api;

public class CrawlRequestMapperTests
{
    private static readonly CrawlLimits Limits = new();

    private static CreateCrawlRequest Request(string scope, int? linkLimit = null, bool? renderJs = null) =>
        new() { ConversationId = Guid.NewGuid(), Scope = scope, Url = "https://a.example/", LinkLimit = linkLimit, RenderJs = renderJs };

    private static NewCrawlJob Job(CreateCrawlRequest request) => CrawlRequestMapper.ToNewJob(request, "u1", Limits).Value;

    private static FluentResults.Result<NewCrawlJob> Mapped(CreateCrawlRequest request, CrawlLimits? limits = null) =>
        CrawlRequestMapper.ToNewJob(request, null, limits ?? Limits);

    private static string Field(FluentResults.IError error) => (string)error.Metadata[CrawlRequestMapper.FieldKey];

    [Fact]
    public void APageRequestTakesTheSettingsOfThePageScope()
    {
        var job = Job(Request("page"));

        (job.OwnerUserId, job.Mode).Should().Be(("u1", "page"));
        job.Settings.Should().Be(new CrawlSettings { MaxDepth = 0, RedirectScope = RedirectScope.AnyHost, Result = ResultKind.Page });
        job.SeedUrls.Should().Equal("https://a.example/");
    }

    [Fact]
    public void ASiteRequestTakesTheSettingsOfTheSiteScopeWhateverTheCaseOfTheName()
    {
        var job = Job(Request("SITE"));

        (job.Mode, job.Settings).Should().Be(("site", new CrawlSettings { SeedFromSitemap = true, RedirectScope = RedirectScope.WwwVariant }));
    }

    [Fact]
    public void ASiteRequestMayOverrideTheLinkLimitOnly()
    {
        var job = Job(Request("site", 20));

        job.Settings.Should().Be(new CrawlSettings { MaxUrls = 20, SeedFromSitemap = true, RedirectScope = RedirectScope.WwwVariant });
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(true, true)]
    public void RenderJsDefaultsToOff(bool? renderJs, bool expected) =>
        Job(Request("page", renderJs: renderJs)).UseJsRendering.Should().Be(expected);

    [Fact]
    public void ALinkLimitOnAPageIsRejectedAndNamesTheField()
    {
        var result = Mapped(Request("page", 5));

        result.Errors.Select(Field).Should().Equal("linkLimit");
        result.Errors[0].Message.Should().Be("The linkLimit cannot be changed in the page scope.");
    }

    [Fact]
    public void EveryProblemOfTheRequestIsCollectedTogether()
    {
        var request = new CreateCrawlRequest { Scope = "site", Url = "ftp://a.example/", LinkLimit = 0 };

        Mapped(request).Errors.Select(Field).Should().BeEquivalentTo("conversationId", "url", "linkLimit");
    }

    [Theory]
    [InlineData("")]
    [InlineData("spider")]
    [InlineData("1")]
    public void AnUnknownScopeIsRejectedAndTheKnownScopesAreListed(string scope)
    {
        var result = Mapped(Request(scope));

        result.Errors.Select(Field).Should().Equal("scope");
        result.Errors[0].Message.Should().Be("The scope must be one of: page, site.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10_001)]
    public void ALinkLimitOutsideItsRangeIsRejected(int linkLimit) =>
        Mapped(Request("site", linkLimit)).Errors.Select(Field).Should().Equal("linkLimit");

    [Fact]
    public void TheRangeComesFromTheLimits() =>
        Mapped(Request("site", 51), new CrawlLimits { MaxLinkLimit = 50 }).Errors.Select(Field).Should().Equal("linkLimit");
}
