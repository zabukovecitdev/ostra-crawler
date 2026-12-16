using SamoBot.Core.Ports;

namespace SamoBot.Tests.Fakes;

public sealed class FakeContentCleaner(CleanedContent? result = null) : IContentCleaner
{
    private readonly CleanedContent _result = result ?? CleanedContent.Of("# Cleaned\n");

    public List<FetchedDocument> Calls { get; } = [];

    public Task<CleanedContent> Clean(FetchedDocument document, CancellationToken ct)
    {
        Calls.Add(document);
        return Task.FromResult(_result);
    }
}
