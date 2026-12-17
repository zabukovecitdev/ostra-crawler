using FluentAssertions;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Tests.Domain;

public class RobotsRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void IsAllowedAppliesDisallowRule()
    {
        var rules = new RobotsRules("a.example", "User-agent: *\nDisallow: /private\n", Now, Now.AddDays(1));

        rules.IsAllowed("/private/x", "OstraCrawler").Should().BeFalse();
        rules.IsAllowed("/public", "OstraCrawler").Should().BeTrue();
    }

    [Fact]
    public void CrawlDelayIsReadFromContent()
    {
        var rules = new RobotsRules("a.example", "User-agent: *\nCrawl-delay: 3\n", Now, Now.AddDays(1));

        rules.CrawlDelay.Should().Be(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void CrawlDelayIsNullWhenContentHasNone()
    {
        var rules = new RobotsRules("a.example", "User-agent: *\nDisallow:\n", Now, Now.AddDays(1));

        rules.CrawlDelay.Should().BeNull();
    }

    [Fact]
    public void AllowAllAllowsEveryPathAndExpiresAfterTtl()
    {
        var rules = RobotsRules.AllowAll("a.example", Now, TimeSpan.FromHours(24));

        rules.IsAllowed("/anything", "OstraCrawler").Should().BeTrue();
        rules.ExpiresAt.Should().Be(Now.AddHours(24));
    }

    [Fact]
    public void DisallowAllBlocksEveryPath()
    {
        var rules = RobotsRules.DisallowAll("a.example", Now, TimeSpan.FromHours(1));

        rules.IsAllowed("/", "OstraCrawler").Should().BeFalse();
        rules.IsAllowed("/anything", "OstraCrawler").Should().BeFalse();
    }
}
