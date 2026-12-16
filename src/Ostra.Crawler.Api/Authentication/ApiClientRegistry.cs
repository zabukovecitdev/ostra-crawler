using System.Security.Cryptography;
using System.Text;
using FluentResults;
using Microsoft.Extensions.Options;

namespace Ostra.Crawler.Api.Authentication;

public sealed class ApiClientRegistry(IOptionsMonitor<ApiClientsOptions> clients, IOptionsMonitor<ApiKeyOptions> legacy)
{
    public const string DefaultClientId = "default";

    public bool HasClients => ConfiguredClients().Any();

    public Result<string> Authenticate(string key)
    {
        var candidate = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        string? matched = null;
        foreach (var (id, hash) in ConfiguredClients())
        {
            if (CryptographicOperations.FixedTimeEquals(candidate, hash) && matched is null)
            {
                matched = id;
            }
        }

        return matched is null ? Result.Fail<string>("Invalid API key.") : Result.Ok(matched);
    }

    private IEnumerable<(string Id, byte[] Hash)> ConfiguredClients()
    {
        foreach (var client in clients.CurrentValue.Clients)
        {
            yield return (client.Id.Trim(), Convert.FromHexString(client.KeyHash));
        }

        var key = legacy.CurrentValue.Key;
        if (!string.IsNullOrEmpty(key))
        {
            yield return (DefaultClientId, SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        }
    }
}
