using FluentResults;

namespace Ostra.Crawler.Core.Jobs;

public sealed class CrawlConflictError() : Error("This conversation already started a crawl of this URL with different options.");

public sealed class DuplicateCrawlKeyError() : Error("A crawl with this key already exists.");
