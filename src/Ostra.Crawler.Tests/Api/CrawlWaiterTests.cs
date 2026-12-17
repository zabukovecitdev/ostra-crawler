using FluentAssertions;
using FluentResults;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Tests.Fakes;
using CrawlProgress = Ostra.Crawler.Api.Crawls.CrawlProgress;

namespace Ostra.Crawler.Tests.Api;

public sealed class CrawlWaiterTests : IDisposable
{
    private readonly FakeTimeProvider _clock = new(TestData.Now);
    private readonly StoppableLifetime _lifetime = new();
    private readonly CrawlJob _job = TestJobs.From(new CrawlSettings { Result = ResultKind.Page }, CrawlJobStatus.Running);
    private int _reads;

    public void Dispose() => _lifetime.Dispose();

    private CrawlWaiter Waiter() => new(_clock, _lifetime);

    private Func<CancellationToken, Task<Result<CrawlProgress>>> SettlesOnRead(int settledRead) => _ =>
    {
        _reads++;
        var done = _reads >= settledRead;
        var status = new CrawlStatus(done ? CrawlStatusService.Completed : CrawlStatusService.Running, done, null);
        return Task.FromResult(Result.Ok(new CrawlProgress(_job, status, JobLinkSummary.Empty, null)));
    };

    private async Task<Result<CrawlProgress>> RunWhileAdvancing(Task<Result<CrawlProgress>> waiting, TimeSpan step)
    {
        while (!waiting.IsCompleted)
        {
            await Task.Delay(10, CancellationToken.None);
            _clock.Advance(step);
        }

        return await waiting;
    }

    [Fact]
    public async Task ASettledCrawlIsReturnedAfterOneReadWithoutWaiting()
    {
        var result = await Waiter().Wait(SettlesOnRead(1), TimeSpan.FromSeconds(30), CancellationToken.None);

        (result.Value.Status.Done, _reads, _clock.GetUtcNow()).Should().Be((true, 1, TestData.Now));
    }

    [Fact]
    public async Task ItReadsAgainWithBackoffUntilTheCrawlSettles()
    {
        var waiting = Waiter().Wait(SettlesOnRead(3), TimeSpan.FromSeconds(30), CancellationToken.None);

        var result = await RunWhileAdvancing(waiting, TimeSpan.FromMilliseconds(250));

        (result.Value.Status.Done, _reads).Should().Be((true, 3));
        (_clock.GetUtcNow() - TestData.Now).Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(750));
    }

    [Fact]
    public async Task AtTheDeadlineTheLastProgressIsReturnedNotAnError()
    {
        var waiting = Waiter().Wait(SettlesOnRead(int.MaxValue), TimeSpan.FromSeconds(5), CancellationToken.None);

        var result = await RunWhileAdvancing(waiting, TimeSpan.FromMilliseconds(250));

        (result.IsSuccess, result.Value.Status.Done).Should().Be((true, false));
        (_clock.GetUtcNow() - TestData.Now).Should().BeCloseTo(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task ShutdownEndsTheWaitEarly()
    {
        var waiting = Waiter().Wait(SettlesOnRead(int.MaxValue), TimeSpan.FromSeconds(30), CancellationToken.None);
        _clock.Advance(TimeSpan.FromMilliseconds(250));

        await _lifetime.StopAsync();
        var result = await waiting;

        result.Value.Status.Done.Should().BeFalse();
        (_clock.GetUtcNow() - TestData.Now).Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task ARequestThatGoesAwayEndsTheWait()
    {
        using var request = new CancellationTokenSource();
        var waiting = Waiter().Wait(_ => SettlesOnRead(int.MaxValue)(CancellationToken.None), TimeSpan.FromSeconds(30), request.Token);

        await request.CancelAsync();
        var result = await waiting;

        result.Value.Status.Done.Should().BeFalse();
        _reads.Should().Be(1);
    }

    private sealed class StoppableLifetime : IHostApplicationLifetime, IDisposable
    {
        private readonly CancellationTokenSource _stopping = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public Task StopAsync() => _stopping.CancelAsync();

        public void StopApplication() => _stopping.Cancel();

        public void Dispose() => _stopping.Dispose();
    }
}
