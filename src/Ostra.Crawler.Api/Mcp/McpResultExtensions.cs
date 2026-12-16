using FluentResults;
using ModelContextProtocol;

namespace Ostra.Crawler.Api.Mcp;

public static class McpResultExtensions
{
    public static T OrThrow<T>(this Result<T> result) =>
        result.IsSuccess ? result.Value : throw new McpException(string.Join(" ", result.Errors.Select(error => error.Message)));
}
