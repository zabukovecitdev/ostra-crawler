using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Tests.Fakes;

public static class TestPresets
{
    public static CrawlSettings Settings(string mode) =>
        mode switch
        {
            "page" => CrawlSettings.SinglePage,
            "site" => new CrawlSettings { RedirectScope = RedirectScope.WwwVariant },
            _ => new CrawlSettings { MaxDepth = 3, MaxUrls = 500, FollowExternalLinks = true }
        };

    public static NewCrawlJob Job(string mode, string url = "https://a.example/") =>
        new(null, [url], false, mode, Settings(mode));
}
