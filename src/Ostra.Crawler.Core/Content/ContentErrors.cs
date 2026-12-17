using FluentResults;

namespace Ostra.Crawler.Core.Content;

public sealed class UnsupportedContentError(string contentType)
    : Error($"No converter handles content of type '{contentType}'.");

public sealed class PageSkippedError(string reason) : Error(reason);

public sealed class ArchiveForbiddenError()
    : Error("The site asked crawlers not to show a stored copy of this page (noarchive).");

public sealed class NotParsedYetError()
    : Error("The page was fetched but is still being processed (not-parsed-yet). Try again in a moment.");
