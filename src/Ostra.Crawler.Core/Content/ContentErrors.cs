using FluentResults;

namespace Ostra.Crawler.Core.Content;

public sealed class UnsupportedContentError(string contentType)
    : Error($"No converter handles content of type '{contentType}'.");

public sealed class PageSkippedError(string reason) : Error(reason);

public sealed class ArchiveForbiddenError()
    : Error("The site asked crawlers not to show a stored copy of this page (noarchive).");
