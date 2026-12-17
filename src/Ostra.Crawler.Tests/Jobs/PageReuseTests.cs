using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Ports;
using Ostra.Crawler.Tests.Fakes;
using FluentResults;

namespace Ostra.Crawler.Tests.Jobs;

public class PageReuseTests
{
    private const string Url = "https://a.example/start";

    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly FakeTimeProvider _clock = new(TestData.Now);
    private readonly FakeEventPublisher _events = new();
    private readonly CrawlJobService _service;

    public PageReuseTests()
    {
        _service = new CrawlJobService(_jobs, new FakeUrlFrontier(), _events, _clock, new CrawlLimits());
    }

    private Task<Result<StartedCrawl>> Start(string owner = "agent-a", int? maxAgeSeconds = null, bool renderJs = false, ICrawlStartGate? gate = null) =>
        _service.CreateAndStart(
            new PageCrawlRequest(TestJobs.Custom(owner, [Url], 0, 1, renderJs), PageKey.For(Url, renderJs), maxAgeSeconds),
            gate ?? OpenCrawlStartGate.Instance,
            default);

    private async Task<CrawlJob> Finished(DateTimeOffset? pageFetchedAt, bool transient = false)
    {
        var job = (await Start()).Value.Job;
        job.Complete(_clock.GetUtcNow());
        if (pageFetchedAt is { } fetchedAt)
        {
            _jobs.PageFetchedAt[job.Token] = fetchedAt;
        }

        if (transient)
        {
            _jobs.TransientFailures.Add(job.Token);
        }

        return job;
    }

    [Fact]
    public async Task ASecondClientAttachesToTheCrawlInFlight()
    {
        var first = (await Start("agent-a")).Value;
        var second = (await Start("agent-b")).Value;

        (first.Cached, second.Cached).Should().Be((false, true));
        second.Job.Token.Should().Be(first.Job.Token);
        _jobs.Keyed.Should().ContainSingle();
    }

    [Fact]
    public async Task AFreshStoredPageIsReusedUntilMaxAgePasses()
    {
        var job = await Finished(_clock.GetUtcNow());

        _clock.Advance(TimeSpan.FromMinutes(59));
        var fresh = (await Start(maxAgeSeconds: 3600)).Value;
        _clock.Advance(TimeSpan.FromMinutes(2));
        var stale = (await Start(maxAgeSeconds: 3600)).Value;

        (fresh.Job.Token, fresh.Cached).Should().Be((job.Token, true));
        (stale.Job.Token == job.Token, stale.Cached).Should().Be((false, false));
    }

    [Fact]
    public async Task AMaxAgeBelowTheFloorIsRaisedSoAClientCannotForceARefetch()
    {
        var job = await Finished(_clock.GetUtcNow());
        _clock.Advance(TimeSpan.FromMinutes(4));

        var again = (await Start(maxAgeSeconds: 0)).Value;

        again.Job.Token.Should().Be(job.Token);
    }

    [Fact]
    public async Task ARecentHardFailureIsReusedButATransientOneIsNot()
    {
        var hard = await Finished(pageFetchedAt: null);
        _clock.Advance(TimeSpan.FromMinutes(1));
        var reused = (await Start()).Value;
        _clock.Advance(TimeSpan.FromMinutes(5));
        var afterWindow = (await Start()).Value;

        reused.Job.Token.Should().Be(hard.Token);
        afterWindow.Job.Token.Should().NotBe(hard.Token);
    }

    [Fact]
    public async Task ATransientFailureIsNeverReused()
    {
        var timedOut = await Finished(pageFetchedAt: null, transient: true);

        var again = (await Start()).Value;

        (again.Job.Token == timedOut.Token, again.Cached).Should().Be((false, false));
    }

    [Fact]
    public async Task ACancelledCrawlIsNeverReused()
    {
        var first = (await Start()).Value.Job;
        first.Cancel(_clock.GetUtcNow());

        var again = (await Start()).Value;

        again.Job.Token.Should().NotBe(first.Token);
    }

    [Fact]
    public async Task TheRenderModeIsPartOfTheKey()
    {
        var plain = (await Start()).Value.Job;

        var rendered = (await Start(renderJs: true)).Value;

        (rendered.Job.Token == plain.Token, rendered.Cached).Should().Be((false, false));
    }

    [Fact]
    public async Task ReuseTakesNoTokenFromTheStartGateAndAnInsertDoes()
    {
        var gate = new CountingGate();
        await Start(gate: gate);

        await Start("agent-b", gate: gate);

        gate.Calls.Should().Be(1);
    }

    [Fact]
    public async Task LosingTheInsertRaceReturnsTheWinner()
    {
        var winner = new CrawlJob { Token = Guid.NewGuid(), SeedUrls = [Url], AllowedHosts = ["a.example"] };
        winner.Start(_clock.GetUtcNow());
        _jobs.RaceWinner = winner;

        var lost = (await Start()).Value;

        (lost.Job.Token, lost.Cached).Should().Be((winner.Token, true));
    }

    [Fact]
    public async Task AFreshPageIsPreferredToANewerHardFailure()
    {
        var page = await Finished(_clock.GetUtcNow());
        _clock.Advance(TimeSpan.FromMinutes(1));
        var failed = new CrawlJob { Token = Guid.NewGuid(), SeedUrls = [Url], AllowedHosts = ["a.example"] };
        failed.Complete(_clock.GetUtcNow());
        _jobs.Keyed.Add(new KeyValuePair<string, CrawlJob>(PageKey.For(Url, false).Hash, failed));

        var again = (await Start()).Value;

        again.Job.Token.Should().Be(page.Token);
    }

    [Fact]
    public async Task APendingCrawlThatNeverStartedIsNotAttachedToOnceItIsStale()
    {
        var abandoned = new CrawlJob { Token = Guid.NewGuid(), SeedUrls = [Url], AllowedHosts = ["a.example"], CreatedAt = _clock.GetUtcNow() };
        _jobs.Keyed.Add(new KeyValuePair<string, CrawlJob>(PageKey.For(Url, false).Hash, abandoned));

        var early = (await Start("agent-b")).Value;
        _clock.Advance(TimeSpan.FromMinutes(2));
        var late = (await Start("agent-c")).Value;

        early.Job.Token.Should().Be(abandoned.Token);
        (late.Job.Token == abandoned.Token, late.Cached).Should().Be((false, false));
    }

    [Fact]
    public async Task ACrawlWhoseCreationEventFailsIsCancelledInsteadOfLeftPending()
    {
        _events.FailOn = CrawlEventTypes.JobCreated;

        var act = () => Start();

        await act.Should().ThrowAsync<OperationCanceledException>();
        _jobs.Keyed.Should().ContainSingle().Which.Value.Status.Should().Be(CrawlJobStatus.Cancelled);
    }

    [Fact]
    public async Task TheActiveCapStillRefusesANewCrawl()
    {
        var service = new CrawlJobService(_jobs, new FakeUrlFrontier(), new FakeEventPublisher(), _clock, new CrawlLimits { MaxActiveCrawlsPerClient = 0 });

        var refused = await service.CreateAndStart(new PageCrawlRequest(TestJobs.Custom("agent-a", [Url], 0, 1, false), PageKey.For(Url, false)), default);

        refused.Errors.Should().ContainSingle(error => error is TooManyRequestsError);
    }

    private sealed class CountingGate : ICrawlStartGate
    {
        public int Calls { get; private set; }

        public Result TryAdmit(string? owner)
        {
            Calls++;
            return Result.Ok();
        }
    }
}
