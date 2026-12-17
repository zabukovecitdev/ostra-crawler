using FluentResults;

namespace Ostra.Crawler.Core.Jobs;

public sealed class DuplicateCrawlKeyError() : Error("A crawl of this page is already in flight.");

public sealed class NotCrawlOwnerError() : Error("Only the client that started this crawl can cancel it.");
