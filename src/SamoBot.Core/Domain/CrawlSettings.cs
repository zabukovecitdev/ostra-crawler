namespace SamoBot.Core.Domain;

public sealed record CrawlSettings
{
    public int? MaxDepth { get; init; }
    public int? MaxUrls { get; init; }
    public int MaxRedirects { get; init; } = 5;
    public bool FollowExternalLinks { get; init; }
    public bool SeedFromSitemap { get; init; }
    public RedirectScope RedirectScope { get; init; } = RedirectScope.SameHost;
    public ResultKind Result { get; init; } = ResultKind.Progress;

    public static CrawlSettings SinglePage { get; } =
        new() { MaxDepth = 0, RedirectScope = RedirectScope.AnyHost, Result = ResultKind.Page };
}
