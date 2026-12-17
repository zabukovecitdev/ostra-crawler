using FluentAssertions;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Tests.Api;

public class CrawlRequestMapperTests
{
    private static CreateCrawlRequest Request(bool? renderJs = null) =>
        new() { ConversationId = Guid.NewGuid(), Url = "https://a.example/", RenderJs = renderJs };

    private static string Field(FluentResults.IError error) => (string)error.Metadata[CrawlRequestMapper.FieldKey];

    [Fact]
    public void ARequestIsAnOwnedFetchOfExactlyTheRequestedUrl()
    {
        var job = CrawlRequestMapper.ToNewJob(Request(), "u1").Value;

        (job.OwnerUserId, job.Mode).Should().Be(("u1", "page"));
        job.SeedUrls.Should().Equal("https://a.example/");
        job.Settings.Should().Be(new CrawlSettings { MaxDepth = 0, RedirectScope = RedirectScope.AnyHost, Result = ResultKind.Page });
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(true, true)]
    public void RenderJsDefaultsToOff(bool? renderJs, bool expected) =>
        CrawlRequestMapper.ToNewJob(Request(renderJs), null).Value.UseJsRendering.Should().Be(expected);

    [Fact]
    public void EveryProblemOfTheRequestIsCollectedTogether()
    {
        var request = new CreateCrawlRequest { Url = "ftp://a.example/" };

        CrawlRequestMapper.ToNewJob(request, null).Errors.Select(Field).Should().BeEquivalentTo("conversationId", "url");
    }
}
