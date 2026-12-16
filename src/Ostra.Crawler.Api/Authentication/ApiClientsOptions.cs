namespace Ostra.Crawler.Api.Authentication;

public sealed class ApiClientsOptions
{
    public const string SectionName = "Api";

    public List<ApiClientEntry> Clients { get; set; } = [];
}

public sealed class ApiClientEntry
{
    public string Id { get; set; } = string.Empty;

    public string KeyHash { get; set; } = string.Empty;
}
