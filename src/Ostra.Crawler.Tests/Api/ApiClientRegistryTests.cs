using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Ostra.Crawler.Api.Authentication;

namespace Ostra.Crawler.Tests.Api;

public class ApiClientRegistryTests
{
    private static string Hash(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private static ApiClientRegistry Registry(string legacyKey = "")
    {
        var clients = new ApiClientsOptions
        {
            Clients = [new ApiClientEntry { Id = "agent-a", KeyHash = Hash("key-a") }, new ApiClientEntry { Id = "agent-b", KeyHash = Hash("key-b").ToUpperInvariant() }]
        };
        return new ApiClientRegistry(new Monitor<ApiClientsOptions>(clients), new Monitor<ApiKeyOptions>(new ApiKeyOptions { Key = legacyKey }));
    }

    [Fact]
    public void AValidKeyAuthenticatesAsItsClient()
    {
        var registry = Registry();

        registry.Authenticate("key-a").Value.Should().Be("agent-a");
        registry.Authenticate("key-b").Value.Should().Be("agent-b");
    }

    [Theory]
    [InlineData("")]
    [InlineData("key-c")]
    [InlineData("key-A")]
    [InlineData("key-a ")]
    public void AnUnknownOrChangedKeyIsRejected(string key)
    {
        Registry().Authenticate(key).IsFailed.Should().BeTrue();
    }

    [Fact]
    public void TheOldSingleKeyStaysWorkingAsTheDefaultClient()
    {
        var registry = Registry(legacyKey: "old-shared-key");

        registry.Authenticate("old-shared-key").Value.Should().Be(ApiClientRegistry.DefaultClientId);
        registry.Authenticate("key-a").Value.Should().Be("agent-a");
    }

    [Fact]
    public void WithoutAnyKeyNoClientsAreConfigured()
    {
        new ApiClientRegistry(new Monitor<ApiClientsOptions>(new ApiClientsOptions()), new Monitor<ApiKeyOptions>(new ApiKeyOptions())).HasClients.Should().BeFalse();
    }

    [Fact]
    public void TheValidatorRefusesADuplicateIdAMalformedHashAndAMissingId()
    {
        var validator = new ApiClientsOptionsValidator();

        validator.Validate(null, new ApiClientsOptions { Clients = [new() { Id = "a", KeyHash = Hash("1") }, new() { Id = "A", KeyHash = Hash("2") }] }).Failed.Should().BeTrue();
        validator.Validate(null, new ApiClientsOptions { Clients = [new() { Id = "a", KeyHash = "not-a-hash" }] }).Failed.Should().BeTrue();
        validator.Validate(null, new ApiClientsOptions { Clients = [new() { Id = " ", KeyHash = Hash("1") }] }).Failed.Should().BeTrue();
        validator.Validate(null, new ApiClientsOptions { Clients = [new() { Id = "a", KeyHash = Hash("1") }] }).Succeeded.Should().BeTrue();
    }

    private sealed class Monitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;

        public T Get(string? name) => value;

        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
