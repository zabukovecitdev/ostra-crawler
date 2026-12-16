using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using SamoBot.Core.Common;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;
using SamoBot.Tests.Fakes;

namespace SamoBot.Tests.Jobs;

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
        var first = await service.CreateAndStart(NewCrawlJob.Custom("agent-a", ["https://a.example/one"], 2, 100, false), CrawlKey.For(conversation, "https://a.example/one"), default);

        var second = await service.CreateAndStart(NewCrawlJob.Custom("agent-a", ["https://a.example/two"], 2, 100, false), CrawlKey.For(conversation, "https://a.example/two"), default);
        var replay = await service.CreateAndStart(NewCrawlJob.Custom("agent-a", ["https://a.example/one"], 2, 100, false), CrawlKey.For(conversation, "https://a.example/one"), default);
        var other = await service.CreateAndStart(NewCrawlJob.Custom("agent-b", ["https://a.example/two"], 2, 100, false), CrawlKey.For(conversation, "https://a.example/two"), default);

        second.Errors.Should().ContainSingle(error => error is TooManyRequestsError);
        replay.Value.Token.Should().Be(first.Value.Token);
        other.IsSuccess.Should().BeTrue();
    }
}
