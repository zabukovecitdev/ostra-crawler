using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Ostra.Crawler.Core.Directives;
using Ostra.Crawler.Core.Directives.Rules;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Directives;

public class DirectiveCompositionTests
{
    [Fact]
    public void TheFetchersKeepExactlyTheHeadersTheRegisteredSourcesRead() =>
        TestDirectives.Headers.Names.Should().BeEquivalentTo("X-Robots-Tag", "Link");

    [Fact]
    public void ADirectiveIsRegisteredUnderEveryDirectiveInterfaceItImplements()
    {
        var provider = new ServiceCollection().AddCrawlDirectives().BuildServiceProvider();

        provider.GetServices<IPagePolicyRule>().Should().Contain(rule => rule is NonCanonicalPageRule);
        provider.GetServices<ICanonicalSource>().Should().HaveCount(2);
        provider.GetServices<IRobotsDirectiveSource>().Should().HaveCount(2);
    }

    [Fact]
    public void AnObjectThatIsNoDirectiveIsRejected() =>
        FluentActions.Invoking(() => new ServiceCollection().AddDirective(new object())).Should().Throw<ArgumentException>();
}
