using FluentAssertions;
using Ostra.Crawler.Core.Crawling;

namespace Ostra.Crawler.Tests.Crawling;

public class BackoffPolicyTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(5, 32)]
    [InlineData(6, 60)]
    [InlineData(50, 60)]
    public void DelayForDoublesEachFailureUpToOneHour(int failCount, int expectedMinutes)
    {
        BackoffPolicy.DelayFor(failCount).Should().Be(TimeSpan.FromMinutes(expectedMinutes));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    public void DelayForConnectionUsesTheQuickScheduleForTheFirstThreeFailures(int failCount, int expectedSeconds)
    {
        BackoffPolicy.DelayForConnection(failCount).Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Theory]
    [InlineData(3, 8)]
    [InlineData(4, 16)]
    [InlineData(6, 60)]
    public void DelayForConnectionReturnsToTheMinuteBackoffAfterTheQuickRetries(int failCount, int expectedMinutes)
    {
        BackoffPolicy.DelayForConnection(failCount).Should().Be(TimeSpan.FromMinutes(expectedMinutes));
    }
}
