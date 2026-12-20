using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using Ostra.Crawler.Adapters.Http;
using Ostra.Crawler.Core.Crawling;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Directives;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Browser;

public sealed partial class BrowserFetcher(
    IOptions<ChromeRenderingOptions> options,
    SafeResolver resolver,
    ResponseHeaderSelection keptHeaders,
    TimeProvider timeProvider,
    ILogger<BrowserFetcher> logger) : IFetcher, IAsyncDisposable
{
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private readonly ChromeCircuit _circuit = new(timeProvider);
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public bool Supports(ClaimedUrl url) => url.UseJsRendering && options.Value.IsAvailable;

    public async Task<FetchResponse> Fetch(ClaimedUrl url, CancellationToken ct)
    {
        var started = timeProvider.GetTimestamp();
        if (!_circuit.TryEnter(out var wait))
        {
            return FetchResponse.ChromeUnavailable(wait, Elapsed(started));
        }

        var recorded = false;
        try
        {
            var response = await FetchEntered(url, started, ct);
            recorded = true;
            return response;
        }
        finally
        {
            if (!recorded)
            {
                _circuit.AbandonTrial();
            }
        }
    }

    private async Task<FetchResponse> FetchEntered(ClaimedUrl url, long started, CancellationToken ct)
    {
        IBrowser browser;
        try
        {
            browser = await EnsureBrowser(ct);
        }
        catch (Exception ex) when (IsCallerCancel(ex, ct))
        {
            throw;
        }
        catch (Exception ex)
        {
            return await ChromeFailed(ex, started);
        }

        return await RenderGuarded(browser, url, started, ct);
    }

    private async Task<FetchResponse> RenderGuarded(IBrowser browser, ClaimedUrl url, long started, CancellationToken ct)
    {
        try
        {
            var response = await Render(browser, url, started, ct).WaitAsync(Total(), timeProvider, ct);
            _circuit.RecordSuccess();
            return response;
        }
        catch (TimeoutException)
        {
            _circuit.RecordSuccess();
            return Failure("timeout", started);
        }
        catch (PlaywrightException ex)
        {
            return await RenderFailed(browser, ex, url, started);
        }
    }

    private async Task<FetchResponse> RenderFailed(IBrowser browser, PlaywrightException ex, ClaimedUrl url, long started)
    {
        LogRenderFailed(ex, url.Url);
        if (ChromeDisconnected(browser, ex))
        {
            return await ChromeFailed(ex, started);
        }

        _circuit.RecordSuccess();
        return Failure(ex.Message, started, ConnectionFailure.CouldNotOpen(ex));
    }

    private async Task<FetchResponse> ChromeFailed(Exception ex, long started)
    {
        LogChromeFailed(ex);
        _circuit.RecordFailure();
        await DropBrowser();
        if (_circuit.TryGetOpenWait(out var wait))
        {
            return FetchResponse.ChromeUnavailable(wait, Elapsed(started));
        }

        var timeout = ConnectionFailure.IsTimeout(ex);
        return Failure(timeout ? "timeout" : ex.Message, started, !timeout && ConnectionFailure.CouldNotOpen(ex));
    }

    private TimeSpan Total() =>
        options.Value.TotalTimeoutMs > 0 ? TimeSpan.FromMilliseconds(options.Value.TotalTimeoutMs) : Timeout.InfiniteTimeSpan;

    private FetchResponse Failure(string error, long started, bool connectionFailed = false) => new()
    {
        StatusCode = 0,
        Error = error,
        ConnectionFailed = connectionFailed,
        ResponseTimeMs = Elapsed(started)
    };

    private long Elapsed(long started) => (long)timeProvider.GetElapsedTime(started).TotalMilliseconds;

    private static bool IsCallerCancel(Exception ex, CancellationToken ct) =>
        ex is OperationCanceledException && ct.IsCancellationRequested;

    private static bool ChromeDisconnected(IBrowser browser, Exception ex) =>
        !browser.IsConnected || MentionsCdp(ex.Message);

    private static bool MentionsCdp(string message) =>
        message.Contains("browser has been closed", StringComparison.OrdinalIgnoreCase)
        || message.Contains("Target closed", StringComparison.OrdinalIgnoreCase)
        || message.Contains("Connection closed", StringComparison.OrdinalIgnoreCase);

    public async ValueTask DisposeAsync()
    {
        await DropBrowserUnlocked();
        _initLock.Dispose();
    }

    private async Task DropBrowser()
    {
        await _initLock.WaitAsync();
        try
        {
            await DropBrowserUnlocked();
        }
        finally
        {
            _initLock.Release();
        }
    }

    private static Task CloseIfConnected(IBrowser browser) =>
        browser.IsConnected ? browser.CloseAsync() : Task.CompletedTask;

    private async Task<FetchResponse> Render(IBrowser browser, ClaimedUrl url, long started, CancellationToken ct)
    {
        var context = await browser.NewContextAsync(ContextOptions());
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(options.Value.DefaultTimeoutMs);
        var guard = new BrowserRequestGuard(resolver, context, page, ct);
        try
        {
            await guard.Attach();
            return await Navigate(page, guard, url, started);
        }
        catch (PlaywrightException) when (guard.PageBlocked)
        {
            return FetchResponse.BlockedAddress();
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    public static BrowserNewContextOptions ContextOptions() => new()
    {
        ServiceWorkers = ServiceWorkerPolicy.Block,
        AcceptDownloads = false
    };

    private async Task<FetchResponse> Navigate(IPage page, BrowserRequestGuard guard, ClaimedUrl url, long started)
    {
        var response = await page.GotoAsync(url.Url, new PageGotoOptions
        {
            Timeout = options.Value.DefaultTimeoutMs,
            WaitUntil = WaitUntilState.NetworkIdle
        });
        if (guard.PageBlocked)
        {
            return FetchResponse.BlockedAddress();
        }

        var html = Encoding.UTF8.GetBytes(await page.ContentAsync());
        var truncated = html.Length > HttpFetcher.MaxBodyBytes;
        return new FetchResponse
        {
            StatusCode = response?.Status ?? 0,
            ContentType = "text/html; charset=utf-8",
            Content = truncated ? html[..HttpFetcher.MaxBodyBytes] : html,
            BodyTruncated = truncated,
            ResponseTimeMs = Elapsed(started),
            ResponseHeaders = response is null
                ? ResponseHeaders.None
                : await keptHeaders.CollectAsync(async name => (IEnumerable<string>?)await response.HeaderValuesAsync(name))
        };
    }

    private async Task<IBrowser> EnsureBrowser(CancellationToken ct)
    {
        await _initLock.WaitAsync(ct);
        try
        {
            if (_browser is null || !_browser.IsConnected)
            {
                await DropBrowserUnlocked();
                _playwright = await Playwright.CreateAsync();
                var endpoint = options.Value.CdpEndpoint!;
                _browser = await _playwright.Chromium.ConnectOverCDPAsync(endpoint);
                LogConnected(endpoint);
            }

            return _browser;
        }
        finally
        {
            _initLock.Release();
        }
    }

    private async Task DropBrowserUnlocked()
    {
        if (_browser is not null)
        {
            await CloseIfConnected(_browser);
            _browser = null;
        }

        _playwright?.Dispose();
        _playwright = null;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "JS render failed for {Url}")]
    private partial void LogRenderFailed(Exception exception, string url);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Connected Playwright to CDP at {Endpoint}")]
    private partial void LogConnected(string endpoint);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Chrome CDP connection failed")]
    private partial void LogChromeFailed(Exception exception);
}
