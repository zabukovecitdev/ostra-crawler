using FluentResults;

namespace Ostra.Crawler.Core.Ports;

public sealed record FetchedDocument(Uri Url, string ContentType, string Body);

public interface IDocumentConverter
{
    bool Supports(FetchedDocument document);

    Result<string> ToMarkdown(FetchedDocument document);
}
