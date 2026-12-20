using FluentAssertions;
using Ostra.Crawler.Core.Crawling;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Crawling;

public class OutcomeClassifierTests
{
    [Theory]
    [InlineData(200)]
    [InlineData(204)]
    [InlineData(299)]
    public void ClassifyStatus2xxReturnsSucceededWithOneDay(int status)
    {
        OutcomeClassifier.Classify(TestData.Response(status), 3).Should().Be(new Succeeded(TimeSpan.FromDays(1)));
    }

    [Theory]
    [InlineData(301)]
    [InlineData(302)]
    [InlineData(303)]
    [InlineData(307)]
    [InlineData(308)]
    public void ClassifyRedirectWithLocationReturnsRedirected(int status)
    {
        OutcomeClassifier.Classify(TestData.Response(status, "/next"), 0).Should().Be(new Redirected("/next"));
    }

    [Fact]
    public void ClassifyChromeUnavailableDefersWithoutUsingAnAttempt()
    {
        var response = FetchResponse.ChromeUnavailable(TimeSpan.FromSeconds(12));

        OutcomeClassifier.Classify(response, 4).Should().Be(new Deferred(TimeSpan.FromSeconds(12)));
    }

    [Fact]
    public void ClassifyChromeUnavailableWithoutAWaitUsesTheCooldown()
    {
        var response = FetchResponse.ChromeUnavailable(TimeSpan.Zero);

        OutcomeClassifier.Classify(response, 0).Should().Be(new Deferred(ChromeCircuit.Cooldown));
    }

    [Fact]
    public void ClassifyRedirectWithoutLocationReturnsDisabledWithHttpStatus()
    {
        OutcomeClassifier.Classify(TestData.Response(301), 0).Should().Be(new Disabled("http-301"));
    }

    [Theory]
    [InlineData(429, "http-429")]
    [InlineData(500, "http-500")]
    [InlineData(503, "http-503")]
    [InlineData(599, "http-599")]
    public void ClassifyRetryableStatusBelowLimitReturnsRetryLaterWithBackoff(int status, string reason)
    {
        var outcome = OutcomeClassifier.Classify(TestData.Response(status), 2);

        outcome.Should().Be(new RetryLater(reason, TimeSpan.FromMinutes(4)));
    }

    [Fact]
    public void ClassifyNetworkErrorReturnsRetryLaterWithErrorText()
    {
        var response = new FetchResponse { StatusCode = 0, Error = "timeout" };

        OutcomeClassifier.Classify(response, 0).Should().Be(new RetryLater("timeout", TimeSpan.FromMinutes(1)));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    public void ClassifyConnectionFailureUsesTheQuickRetrySchedule(int failCount, int expectedSeconds)
    {
        var response = ConnectionFailure();

        OutcomeClassifier.Classify(response, failCount)
            .Should().Be(new RetryLater("connection refused", TimeSpan.FromSeconds(expectedSeconds)));
    }

    [Fact]
    public void ClassifyConnectionFailureAfterTheQuickRetriesReturnsToTheMinuteBackoff()
    {
        OutcomeClassifier.Classify(ConnectionFailure(), 3)
            .Should().Be(new RetryLater("connection refused", TimeSpan.FromMinutes(8)));
    }

    [Fact]
    public void ClassifyConnectionFailureAtTheAttemptLimitReturnsDisabledMaxFailures()
    {
        OutcomeClassifier.Classify(ConnectionFailure(), 4).Should().Be(new Disabled("max-failures"));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    public void ClassifyTimeoutKeepsTheMinuteBackoff(int failCount, int expectedMinutes)
    {
        var response = new FetchResponse { StatusCode = 0, Error = "timeout" };

        OutcomeClassifier.Classify(response, failCount)
            .Should().Be(new RetryLater("timeout", TimeSpan.FromMinutes(expectedMinutes)));
    }

    [Fact]
    public void ClassifyStatusZeroWithoutAnErrorUsesTheNetworkErrorReason()
    {
        var response = new FetchResponse { StatusCode = 0 };

        OutcomeClassifier.Classify(response, 0).Should().Be(new RetryLater("network-error", TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void ClassifyStatusZeroWithoutAConnectionFlagKeepsTheMinuteBackoff()
    {
        var response = new FetchResponse { StatusCode = 0, Error = "connection refused" };

        OutcomeClassifier.Classify(response, 0).Should().Be(new RetryLater("connection refused", TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void ClassifyTimeoutIgnoresAConnectionFailedFlag()
    {
        var response = new FetchResponse { StatusCode = 0, Error = "timeout", ConnectionFailed = true };

        OutcomeClassifier.Classify(response, 0).Should().Be(new RetryLater("timeout", TimeSpan.FromMinutes(1)));
    }

    [Theory]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public void ClassifyRetryableHttpStatusIgnoresAConnectionFailedFlag(int status)
    {
        var response = TestData.Response(status) with { ConnectionFailed = true };

        OutcomeClassifier.Classify(response, 0).Should().Be(new RetryLater($"http-{status}", TimeSpan.FromMinutes(1)));
    }

    private static FetchResponse ConnectionFailure() => new()
    {
        StatusCode = 0,
        Error = "connection refused",
        ConnectionFailed = true
    };

    [Theory]
    [InlineData(0)]
    [InlineData(429)]
    [InlineData(500)]
    public void ClassifyRetryableStatusAtLimitReturnsDisabledMaxFailures(int status)
    {
        OutcomeClassifier.Classify(TestData.Response(status), 4).Should().Be(new Disabled("max-failures"));
    }

    [Theory]
    [InlineData(400, "http-400")]
    [InlineData(404, "http-404")]
    [InlineData(410, "http-410")]
    [InlineData(304, "http-304")]
    public void ClassifyOtherStatusReturnsDisabledWithHttpStatus(int status, string reason)
    {
        OutcomeClassifier.Classify(TestData.Response(status), 0).Should().Be(new Disabled(reason));
    }
}
