using System.Security.Claims;
using System.Text.Encodings.Web;
using FluentResults;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Ostra.Crawler.Api.Authentication;

public class ApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-Api-Key";

    private readonly ApiClientRegistry _clients;

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ApiClientRegistry clients)
        : base(options, logger, encoder)
    {
        _clients = clients;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var keyHeader))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!_clients.HasClients)
        {
            return Task.FromResult(AuthenticateResult.Fail("API key not configured on server."));
        }

        var client = keyHeader.Count == 1 ? _clients.Authenticate(keyHeader[0] ?? string.Empty) : Result.Fail<string>("Invalid API key.");
        if (client.IsFailed)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid API key."));
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, client.Value),
            new Claim(ClaimTypes.Name, client.Value)
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

public class ApiKeyOptions
{
    public const string SectionName = "DashboardApi";

    public string Key { get; set; } = string.Empty;
}
