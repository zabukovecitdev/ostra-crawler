using System.Text.Json;

namespace Ostra.Crawler.Core.Common;

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
