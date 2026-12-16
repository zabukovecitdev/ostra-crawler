using FluentResults;

namespace SamoBot.Core.Content;

public sealed class UnsupportedContentError(string contentType)
    : Error($"No converter handles content of type '{contentType}'.");

public sealed class PageSkippedError(string reason) : Error(reason);
