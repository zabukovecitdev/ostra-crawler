using FluentAssertions;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Tests.Jobs;

public class CrawlReadinessTests
{
    private static readonly CrawlStatus Running = new(CrawlStatusService.Running, false, null);

    [Theory]
    [InlineData(LinkState.Queued, false)]
    [InlineData(LinkState.Fetching, false)]
    [InlineData(LinkState.Retrying, false)]
    [InlineData(LinkState.Parsing, false)]
    [InlineData(LinkState.Indexing, true)]
    [InlineData(LinkState.Indexed, true)]
    [InlineData(LinkState.NotIndexed, true)]
    [InlineData(LinkState.Skipped, false)]
    [InlineData(LinkState.Failed, false)]
    public void APageIsSettledOnceItIsParsed(LinkState state, bool settled) =>
        CrawlReadiness.IsSettled(Running, new JobLinkFacts { State = state }).Should().Be(settled);

    [Theory]
    [InlineData(CrawlStatusService.Completed)]
    [InlineData(CrawlStatusService.Failed)]
    [InlineData(CrawlStatusService.Cancelled)]
    public void AFinishedCrawlIsSettledWithOrWithoutAPage(string word) =>
        CrawlReadiness.IsSettled(new CrawlStatus(word, true, null), null).Should().BeTrue();

    [Fact]
    public void ACrawlWithNoPageYetIsNotSettled() =>
        CrawlReadiness.IsSettled(Running, null).Should().BeFalse();
}
