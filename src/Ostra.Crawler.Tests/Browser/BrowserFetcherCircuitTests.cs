using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Adapters.Browser;
using Ostra.Crawler.Adapters.Http;
using Ostra.Crawler.Core.Crawling;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Browser;

public class BrowserFetcherCircuitTests
{
    private readonly FakeTimeProvider _time = new(TestData.Now);

    [Fact]
    public async Task RepeatedChromeConnectionFailuresOpenTheCircuitAndLaterFetchesWait()
    {
        await using var fetcher = Fetcher();
        var url = TestData.Url(useJsRendering: true);

        for (var i = 0; i < ChromeCircuit.FailureThreshold; i++)
        {
            var failed = await fetcher.Fetch(url, default);
            failed.StatusCode.Should().Be(0);
            failed.RendererUnavailable.Should().Be(i == ChromeCircuit.FailureThreshold - 1);
        }

        var blocked = await fetcher.Fetch(url, default);

        blocked.RendererUnavailable.Should().BeTrue();
        blocked.Error.Should().Be(Deferred.Reason);
        blocked.RetryAfter.Should().Be(ChromeCircuit.Cooldown);
    }

    [Fact]
    public async Task AfterTheCooldownTheFetcherTriesChromeAgain()
    {
        await using var fetcher = Fetcher();
        var url = TestData.Url(useJsRendering: true);
        await OpenCircuit(fetcher, url);
        _time.Advance(ChromeCircuit.Cooldown);

        var trial = await fetcher.Fetch(url, default);

        trial.RendererUnavailable.Should().BeTrue();
        trial.RetryAfter.Should().Be(ChromeCircuit.Cooldown);
    }

    [Fact]
    public async Task NonJsUrlsAreNotSupportedByTheBrowserFetcher()
    {
        await using var fetcher = Fetcher();

        fetcher.Supports(TestData.Url()).Should().BeFalse();
        fetcher.Supports(TestData.Url(useJsRendering: true)).Should().BeTrue();
    }

    private static async Task OpenCircuit(BrowserFetcher fetcher, ClaimedUrl url)
    {
        for (var i = 0; i < ChromeCircuit.FailureThreshold; i++)
        {
            await fetcher.Fetch(url, default);
        }
    }

    private BrowserFetcher Fetcher() =>
        new(
            Options.Create(new ChromeRenderingOptions { Enabled = true, CdpEndpoint = "http://127.0.0.1:1" }),
            new SafeResolver(new LocalDns(), new FakeHostAddressCache(), Options.Create(new CrawlerNetworkOptions()), _time),
            TestDirectives.Headers,
            _time,
            NullLogger<BrowserFetcher>.Instance);

    private sealed class LocalDns : IDnsResolver
    {
        public Task<IReadOnlyList<IPAddress>> Resolve(string host, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);
    }
}
