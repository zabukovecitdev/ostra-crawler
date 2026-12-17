using FluentAssertions;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Tests.Jobs;

public class CrawlKeyTests
{
    private static readonly Guid Conversation = Guid.NewGuid();

    [Fact]
    public void EquivalentUrlsInTheSameConversationShareAKey()
    {
        CrawlKey.For(Conversation, "https://A.example/start#top").Hash.Should().Be(CrawlKey.For(Conversation, "https://a.example/start").Hash);
    }

    [Fact]
    public void AnotherConversationOrUrlGetsAnotherKey()
    {
        var key = CrawlKey.For(Conversation, "https://a.example/start");

        CrawlKey.For(Guid.NewGuid(), "https://a.example/start").Hash.Should().NotBe(key.Hash);
        CrawlKey.For(Conversation, "https://a.example/other").Hash.Should().NotBe(key.Hash);
    }
}
