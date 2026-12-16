using SamoBot.Core.Domain;

namespace SamoBot.Tests.Fakes;

public static class TestPresets
{
    public static CrawlSettings Settings(string mode) =>
        CrawlScopes.TryGetDefaults(mode, out var settings)
            ? settings
            : new CrawlSettings { MaxDepth = 3, MaxUrls = 500, FollowExternalLinks = true };

    public static NewCrawlJob Job(string mode, string url = "https://a.example/") =>
        new(null, [url], false, mode, Settings(mode));
}
