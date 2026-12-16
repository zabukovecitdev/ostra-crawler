namespace SamoBot.Core.Domain;

public sealed record NewCrawlJob(
    string? OwnerUserId,
    IReadOnlyList<string> SeedUrls,
    bool UseJsRendering,
    string Mode,
    CrawlSettings Settings);
