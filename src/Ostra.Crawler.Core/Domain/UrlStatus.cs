using System.Text.Json.Serialization;

namespace Ostra.Crawler.Core.Domain;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum UrlStatus
{
    Idle,
    InFlight,
    Disabled
}
