using FluentAssertions;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Tests.Jobs;

public class PageKeyTests
{
    [Fact]
    public void UrlsThatNormalizeAlikeShareAKey()
    {
        PageKey.For("https://A.example/start#top", false).Should().Be(PageKey.For("https://a.example/start", false));
        PageKey.For("https://a.example/start?utm_source=x", false).Should().Be(PageKey.For("https://a.example/start", false));
    }

    [Fact]
    public void AnotherUrlOrRenderModeGetsAnotherKey()
    {
        var key = PageKey.For("https://a.example/start", false);

        PageKey.For("https://a.example/start", true).Should().NotBe(key);
        PageKey.For("https://a.example/other", false).Should().NotBe(key);
        key.Hash.Should().HaveLength(64);
    }
}
