using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Ostra.Crawler.Api.Authentication;

public sealed partial class ApiClientsOptionsValidator : IValidateOptions<ApiClientsOptions>
{
    public ValidateOptionsResult Validate(string? name, ApiClientsOptions options)
    {
        var problems = options.Clients.SelectMany(Problems).ToList();
        var duplicates = options.Clients
            .Where(client => client.Id.Trim().Length > 0)
            .GroupBy(client => client.Id.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => $"Api:Clients has the Id '{group.Key}' more than once.");
        problems.AddRange(duplicates);
        return problems.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problems);
    }

    private static IEnumerable<string> Problems(ApiClientEntry client)
    {
        if (string.IsNullOrWhiteSpace(client.Id))
        {
            yield return "Api:Clients has a client without an Id.";
        }

        if (!Sha256Hex().IsMatch(client.KeyHash))
        {
            yield return $"Api:Clients '{client.Id}' needs a KeyHash of 64 hexadecimal characters (the SHA-256 of its key).";
        }
    }

    [GeneratedRegex("^[0-9a-fA-F]{64}$")]
    private static partial Regex Sha256Hex();
}
