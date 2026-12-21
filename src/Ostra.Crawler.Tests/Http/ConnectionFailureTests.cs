using System.Net.Http;
using System.Net.Sockets;
using FluentAssertions;
using Ostra.Crawler.Adapters.Http;

namespace Ostra.Crawler.Tests.Http;

public class ConnectionFailureTests
{
    [Theory]
    [InlineData("connection refused")]
    [InlineData("Connection refused (127.0.0.1:1)")]
    [InlineData("No route to host (a.example:80)")]
    [InlineData("Name or service not known (missing.example:80)")]
    [InlineData("connect EHOSTUNREACH 172.31.251.10:9222")]
    [InlineData("BrowserType.connect_over_cdp: connect ECONNREFUSED 127.0.0.1:9222")]
    [InlineData("Page.goto: net::ERR_CONNECTION_REFUSED at https://a.example/")]
    [InlineData("net::ERR_NAME_NOT_RESOLVED at https://missing.example/")]
    [InlineData("net::ERR_ADDRESS_UNREACHABLE at https://a.example/")]
    public void CouldNotOpenRecognisesAConnectionThatNeverOpened(string message) =>
        ConnectionFailure.CouldNotOpen(message).Should().BeTrue();

    [Theory]
    [InlineData("timeout")]
    [InlineData("Timeout 30000ms exceeded")]
    [InlineData("Connect to a.example:443 timed out.")]
    [InlineData("connect ETIMEDOUT 172.31.251.10:9222")]
    [InlineData("net::ERR_CONNECTION_TIMED_OUT at https://a.example/")]
    [InlineData("net::ERR_TIMED_OUT at https://a.example/")]
    [InlineData("The operation was canceled.")]
    public void CouldNotOpenRejectsATimeout(string message) =>
        ConnectionFailure.CouldNotOpen(message).Should().BeFalse();

    [Fact]
    public void CouldNotOpenReadsARefusedSocket()
    {
        var error = new HttpRequestException("Connection refused", new SocketException((int)SocketError.ConnectionRefused));

        ConnectionFailure.CouldNotOpen(error).Should().BeTrue();
        ConnectionFailure.IsTimeout(error).Should().BeFalse();
    }

    [Fact]
    public void CouldNotOpenReadsADnsFailure()
    {
        var error = new HttpRequestException("Name or service not known", new SocketException((int)SocketError.HostNotFound));

        ConnectionFailure.CouldNotOpen(error).Should().BeTrue();
    }

    [Fact]
    public void AConnectTimeoutWrappedAsAConnectionErrorIsATimeout()
    {
        var error = new HttpRequestException(
            HttpRequestError.ConnectionError,
            "Connect timed out.",
            new TimeoutException("Connect timed out."));

        ConnectionFailure.IsTimeout(error).Should().BeTrue();
        ConnectionFailure.CouldNotOpen(error).Should().BeFalse();
    }

    [Fact]
    public void ASocketTimeoutIsATimeout()
    {
        var error = new SocketException((int)SocketError.TimedOut);

        ConnectionFailure.IsTimeout(error).Should().BeTrue();
        ConnectionFailure.CouldNotOpen(error).Should().BeFalse();
    }

    [Fact]
    public void APlaywrightCdpFailureCouldNotOpenTheConnection()
    {
        var error = new InvalidOperationException("connect EHOSTUNREACH 172.31.251.10:9222");

        ConnectionFailure.CouldNotOpen(error).Should().BeTrue();
    }
}
