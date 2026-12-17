namespace Ostra.Crawler.Adapters.Postgres;

internal static class PageSql
{
    public const string StoredPages = $"""
        SELECT u."Id" AS "PageId", f."ObjectName", COALESCE(f."FinalUrl", u."Url") AS "Url", d."Policy", f."ContentType",
               f."BodyTruncated" AS "CutAtCrawl", f."FetchedAt",
               d."Id" IS NOT NULL AS "Parsed"
        FROM "{TableNames.DiscoveredUrls}" u
        CROSS JOIN LATERAL (
            SELECT x."Id", x."ObjectName", x."FinalUrl", x."ContentType", x."BodyTruncated", x."FetchedAt"
            FROM "{TableNames.UrlFetches}" x
            WHERE x."DiscoveredUrlId" = u."Id" AND x."ObjectName" IS NOT NULL
            ORDER BY x."FetchedAt" DESC, x."Id" DESC
            LIMIT 1
        ) f
        LEFT JOIN "{TableNames.ParsedDocuments}" d ON d."UrlFetchId" = f."Id"
        WHERE u."CrawlJobId" = @JobId AND u."Id" > @After
        ORDER BY u."Id"
        LIMIT @Limit
        """;
}
