using FluentResults;

namespace Ostra.Crawler.Core.Ports;

public interface ICrawlStartGate
{
    Result TryAdmit(string? owner);
}

public sealed class OpenCrawlStartGate : ICrawlStartGate
{
    public static readonly OpenCrawlStartGate Instance = new();

    public Result TryAdmit(string? owner) => Result.Ok();
}
