using System.Net.Http;
using System.Net.Sockets;

namespace Ostra.Crawler.Adapters.Http;

internal static class ConnectionFailure
{
    private static readonly string[] TimeoutTokens =
    [
        "timeout", "timed out", "etimedout", "err_connection_timed_out", "err_timed_out"
    ];

    private static readonly string[] OpenFailureTokens =
    [
        "connection refused", "no route to host", "network is unreachable", "network unreachable",
        "name or service not known", "no such host", "nodename nor servname", "failed to connect",
        "econnrefused", "ehostunreach", "enetunreach", "enotfound", "eai_again", "eaddrnotavail",
        "err_connection_refused", "err_connection_failed", "err_address_unreachable",
        "err_network_unreachable", "err_name_not_resolved", "err_name_resolution_failed",
        "err_internet_disconnected", "err_proxy_connection_failed", "err_tunnel_connection_failed",
        "err_socks_connection_failed", "err_address_invalid"
    ];

    private static readonly HashSet<SocketError> OpenFailureSockets =
    [
        SocketError.ConnectionRefused,
        SocketError.HostUnreachable,
        SocketError.NetworkUnreachable,
        SocketError.HostNotFound,
        SocketError.TryAgain,
        SocketError.NoData,
        SocketError.AddressNotAvailable,
        SocketError.NetworkDown,
        SocketError.HostDown
    ];

    public static bool IsTimeout(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is TimeoutException || IsTimedOutSocket(current) || IsTimeout(current.Message))
            {
                return true;
            }
        }

        return false;
    }

    public static bool CouldNotOpen(Exception exception) => !IsTimeout(exception) && ChainCouldNotOpen(exception);

    public static bool CouldNotOpen(string? message) => !IsTimeout(message) && HasToken(message, OpenFailureTokens);

    private static bool ChainCouldNotOpen(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (IsOpenFailure(current))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOpenFailure(Exception exception) =>
        IsOpenSocket(exception) || IsOpenHttp(exception) || CouldNotOpen(exception.Message);

    private static bool IsOpenSocket(Exception exception) =>
        exception is SocketException socket && OpenFailureSockets.Contains(socket.SocketErrorCode);

    private static bool IsOpenHttp(Exception exception) =>
        exception is HttpRequestException http && http.HttpRequestError is HttpRequestError.ConnectionError
            or HttpRequestError.NameResolutionError;

    private static bool IsTimedOutSocket(Exception exception) =>
        exception is SocketException { SocketErrorCode: SocketError.TimedOut };

    private static bool IsTimeout(string? message) => HasToken(message, TimeoutTokens);

    private static bool HasToken(string? message, string[] tokens)
    {
        if (string.IsNullOrEmpty(message))
        {
            return false;
        }

        return tokens.Any(token => message.Contains(token, StringComparison.OrdinalIgnoreCase));
    }
}
