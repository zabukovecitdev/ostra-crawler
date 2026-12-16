namespace SamoBot.Core.Ports;

public interface IContentCleaner
{
    Task<CleanedContent> Clean(FetchedDocument document, CancellationToken ct);
}

public sealed record FetchedDocument(Uri Url, string? ContentType, string Body);

public sealed record CleanedContent(string? Markdown, string? SkipReason)
{
    public static CleanedContent Of(string markdown) => new(markdown, null);

    public static CleanedContent Skip(string reason) => new(null, reason);
}
