using System.Text.Json;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Directives;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Adapters.Postgres;

internal static class ResponseHeadersJson
{
    public static string? Write(ResponseHeaders? headers) =>
        headers is null || headers.IsEmpty ? null : JsonSerializer.Serialize(headers.ToDictionary(), JsonDefaults.Options);

    public static ResponseHeaders Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return ResponseHeaders.None;
        }

        try
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(json, JsonDefaults.Options) ?? [];
            return new ResponseHeaders(values.Select(pair => new KeyValuePair<string, IReadOnlyList<string>>(pair.Key, pair.Value)));
        }
        catch (JsonException)
        {
            return ResponseHeaders.None;
        }
    }
}

internal static class PagePolicyJson
{
    public static PagePolicy Read(string json) =>
        JsonSerializer.Deserialize<PagePolicy>(json, JsonDefaults.Options)
        ?? throw new JsonException("A stored page policy is the JSON null literal.");
}
