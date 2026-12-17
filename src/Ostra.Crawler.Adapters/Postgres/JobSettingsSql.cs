namespace Ostra.Crawler.Adapters.Postgres;

internal static class JobSettingsSql
{
    public const string MaxUrls = """(j."Settings" ->> 'maxUrls')::int""";
    public const string FollowExternalLinks = """COALESCE((j."Settings" ->> 'followExternalLinks')::boolean, false)""";
}
