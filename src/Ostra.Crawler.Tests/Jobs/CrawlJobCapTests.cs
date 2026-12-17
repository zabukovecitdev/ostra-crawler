using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Jobs;

public class CrawlJobCapTests
{
    private readonly FakeCrawlJobRepository _jobs = new();

    private CrawlJobService Service() => new(
        _jobs, new FakeUrlFrontier(), new FakeEventPublisher(), new FakeTimeProvider(TestData.Now),
        new CrawlLimits { MaxUrlsPerJob = 1000, MaxActiveCrawlsPerClient = 1 });

    [Fact]
    public async Task ACrawlBeyondTheClientCapIsRefusedAndAReplayIsStillAnswered()
    {
        var service = Service();
        var conversation = Guid.NewGuid();
        var first = await service.CreateAndStart(TestJobs.Custom("agent-a", ["https://a.example/one"], 2, 100, false), CrawlKey.For(conversation, "https://a.example/one"), default);

        var second = await service.CreateAndStart(TestJobs.Custom("agent-a", ["https://a.example/two"], 2, 100, false), CrawlKey.For(conversation, "https://a.example/two"), default);
        var replay = await service.CreateAndStart(TestJobs.Custom("agent-a", ["https://a.example/one"], 2, 100, false), CrawlKey.For(conversation, "https://a.example/one"), default);
        var other = await service.CreateAndStart(TestJobs.Custom("agent-b", ["https://a.example/two"], 2, 100, false), CrawlKey.For(conversation, "https://a.example/two"), default);

        second.Errors.Should().ContainSingle(error => error is TooManyRequestsError);
        replay.Value.Token.Should().Be(first.Value.Token);
        other.IsSuccess.Should().BeTrue();
    }
}
