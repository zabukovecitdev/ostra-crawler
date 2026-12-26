using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Core.Crawling;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Crawling;

public class ChromeCircuitTests
{
    private readonly FakeTimeProvider _time = new(TestData.Now);
    private readonly ChromeCircuit _circuit;

    public ChromeCircuitTests() => _circuit = new ChromeCircuit(_time);

    [Fact]
    public void AClosedCircuitAllowsRequests()
    {
        _circuit.TryEnter(out var wait).Should().BeTrue();
        wait.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void ThreeChromeFailuresInARowOpenTheCircuit()
    {
        Failures(2);
        _circuit.TryEnter(out _).Should().BeTrue();

        _circuit.RecordFailure();

        _circuit.TryEnter(out var wait).Should().BeFalse();
        wait.Should().Be(ChromeCircuit.Cooldown);
    }

    [Fact]
    public void AnOpenCircuitRejectsRequestsUntilTheCooldownEnds()
    {
        Failures(ChromeCircuit.FailureThreshold);
        _time.Advance(TimeSpan.FromSeconds(29));

        _circuit.TryEnter(out var wait).Should().BeFalse();
        wait.Should().Be(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void AfterTheCooldownOneTrialRequestIsAllowed()
    {
        Failures(ChromeCircuit.FailureThreshold);
        _time.Advance(ChromeCircuit.Cooldown);

        _circuit.TryEnter(out _).Should().BeTrue();
        _circuit.TryEnter(out var wait).Should().BeFalse();
        wait.Should().Be(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void ASuccessfulTrialClosesTheCircuit()
    {
        Failures(ChromeCircuit.FailureThreshold);
        _time.Advance(ChromeCircuit.Cooldown);
        _circuit.TryEnter(out _).Should().BeTrue();

        _circuit.RecordSuccess();

        _circuit.TryEnter(out _).Should().BeTrue();
        _circuit.TryEnter(out _).Should().BeTrue();
    }

    [Fact]
    public void AFailedTrialOpensTheCircuitAgain()
    {
        Failures(ChromeCircuit.FailureThreshold);
        _time.Advance(ChromeCircuit.Cooldown);
        _circuit.TryEnter(out _).Should().BeTrue();

        _circuit.RecordFailure();

        _circuit.TryEnter(out var wait).Should().BeFalse();
        wait.Should().Be(ChromeCircuit.Cooldown);
    }

    [Fact]
    public void TryGetOpenWaitReportsTheRemainingCooldown()
    {
        Failures(ChromeCircuit.FailureThreshold);
        _time.Advance(TimeSpan.FromSeconds(10));

        _circuit.TryGetOpenWait(out var wait).Should().BeTrue();
        wait.Should().Be(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void AnAbandonedTrialLetsTheNextRequestTryChrome()
    {
        Failures(ChromeCircuit.FailureThreshold);
        _time.Advance(ChromeCircuit.Cooldown);
        _circuit.TryEnter(out _).Should().BeTrue();

        _circuit.AbandonTrial();

        _circuit.TryEnter(out _).Should().BeTrue();
    }

    [Fact]
    public void ASuccessClearsATrialSoALaterOpenCircuitCanBeTriedAgain()
    {
        Failures(ChromeCircuit.FailureThreshold);
        _time.Advance(ChromeCircuit.Cooldown);
        _circuit.TryEnter(out _).Should().BeTrue();
        _circuit.RecordSuccess();
        Failures(ChromeCircuit.FailureThreshold);
        _time.Advance(ChromeCircuit.Cooldown);

        _circuit.TryEnter(out _).Should().BeTrue();
    }

    [Fact]
    public void ASuccessResetsTheFailureCount()
    {
        Failures(2);
        _circuit.RecordSuccess();
        Failures(2);

        _circuit.TryEnter(out _).Should().BeTrue();
    }

    private void Failures(int count)
    {
        for (var i = 0; i < count; i++)
        {
            _circuit.RecordFailure();
        }
    }
}
