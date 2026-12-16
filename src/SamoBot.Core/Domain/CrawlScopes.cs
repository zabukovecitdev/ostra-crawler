using System.Diagnostics.CodeAnalysis;

namespace SamoBot.Core.Domain;

public static class CrawlScopes
{
    public const string Page = "page";
    public const string Site = "site";
    public const string Legacy = "custom";

    public static IReadOnlyList<string> Names { get; } = [Page, Site];

    public static bool TryGetDefaults(string? scope, [NotNullWhen(true)] out CrawlSettings? settings)
    {
        settings = scope?.Trim().ToLowerInvariant() switch
        {
            Page => new CrawlSettings { MaxDepth = 0, RedirectScope = RedirectScope.AnyHost, Result = ResultKind.Page },
            Site => new CrawlSettings { SeedFromSitemap = true, RedirectScope = RedirectScope.WwwVariant },
            _ => null
        };
        return settings is not null;
    }

    public static bool AllowsLinkLimit(string scope) => scope == Site;
}
