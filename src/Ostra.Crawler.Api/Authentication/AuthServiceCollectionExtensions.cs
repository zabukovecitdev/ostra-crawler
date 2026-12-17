using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Ostra.Crawler.Api.Authentication;

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddOstraCrawlerAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ApiKeyOptions>()
            .Bind(configuration.GetSection(ApiKeyOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<ApiKeyOptions>, ApiKeyOptionsValidator>();
        services.AddOptions<ApiClientsOptions>()
            .Bind(configuration.GetSection(ApiClientsOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<ApiClientsOptions>, ApiClientsOptionsValidator>();
        services.AddSingleton<ApiClientRegistry>();

        services.AddAuthentication(ApiKeyAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationHandler.SchemeName, _ => { });
        services.AddAuthorization();
        return services;
    }

    public static IApplicationBuilder UseOstraCrawlerAuthentication(this IApplicationBuilder app) => app.UseAuthentication();

    public static IApplicationBuilder UseOstraCrawlerAuthorization(this IApplicationBuilder app) => app.UseAuthorization();
}
