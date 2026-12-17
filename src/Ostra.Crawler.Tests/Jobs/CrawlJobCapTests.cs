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
        var first = await service.CreateAndStart(new PageCrawlRequest(TestJobs.Custom("agent-a", ["https://a.example/one"], 2, 100, false), PageKey.For("https://a.example/one", false)), default);

        var second = await service.CreateAndStart(new PageCrawlRequest(TestJobs.Custom("agent-a", ["https://a.example/two"], 2, 100, false), PageKey.For("https://a.example/two", false)), default);
        var replay = await service.CreateAndStart(new PageCrawlRequest(TestJobs.Custom("agent-a", ["https://a.example/one"], 2, 100, false), PageKey.For("https://a.example/one", false)), default);
        var other = await service.CreateAndStart(new PageCrawlRequest(TestJobs.Custom("agent-b", ["https://a.example/three"], 2, 100, false), PageKey.For("https://a.example/three", false)), default);

        second.Errors.Should().ContainSingle(error => error is TooManyRequestsError);
        replay.Value.Job.Token.Should().Be(first.Value.Job.Token);
        other.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ARefusedStartStillReturnsACrawlThatAConcurrentRequestJustStarted()
    {
        var key = PageKey.For("https://a.example/one", false);
        var winner = CrawlJob.Create(TestJobs.Custom("agent-b", ["https://a.example/one"], 2, 100, false), TestData.Now).Value;
        winner.Start(TestData.Now);
        var gate = new RacingGate(() => _jobs.Keyed.Add(new KeyValuePair<string, CrawlJob>(key.Hash, winner)));

        var result = await Service().CreateAndStart(new PageCrawlRequest(TestJobs.Custom("agent-a", ["https://a.example/one"], 2, 100, false), key), gate, default);

        (result.Value.Job.Token, result.Value.Cached).Should().Be((winner.Token, true));
    }

    private sealed class RacingGate(Action race) : Ostra.Crawler.Core.Ports.ICrawlStartGate
    {
        public FluentResults.Result TryAdmit(string? owner)
        {
            race();
            return FluentResults.Result.Fail(new TooManyRequestsError("Too many crawls started.", 5));
        }
    }
}
