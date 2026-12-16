namespace Ostra.Crawler.Api.Crawls;

public static class CrawlRoutes
{
    public const string Base = "/api/v1/crawls";

    public static string Status(Guid token) => $"{Base}/{token}";

    public static string Content(Guid token) => $"{Base}/{token}/content";
}
