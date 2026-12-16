using FluentResults;
using SamoBot.Core.Content;
using SamoBot.Core.Ports;

namespace SamoBot.Tests.Fakes;

public sealed class FakeMarkdownPipeline(Result<string>? result = null) : IMarkdownPipeline
{
    private readonly Result<string> _result = result ?? Result.Ok("# Cleaned\n");

    public List<FetchedDocument> Calls { get; } = [];

    public Task<Result<string>> Render(FetchedDocument document, CancellationToken ct)
    {
        Calls.Add(document);
        return Task.FromResult(_result);
    }
}
