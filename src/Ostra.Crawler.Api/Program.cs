using Microsoft.OpenApi.Models;
using Ostra.Crawler.Api.Authentication;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Hosting;
using Ostra.Crawler.Api.Mcp;
using Ostra.Crawler.Adapters;
using Ostra.Crawler.Adapters.Http;
using Ostra.Crawler.Core;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOstraCrawlerCore();
builder.Services.AddOstraCrawlerAdapters(builder.Configuration);
builder.Services.AddOstraCrawlerHealth();

builder.Services.AddOstraCrawlerAuth(builder.Configuration);

builder.Services.AddOstraCrawlerForwardedHeaders(builder.Configuration);
builder.Services.AddOstraCrawlerRateLimiting(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Ostra Crawler API", Version = "v1" });
    options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Description = "Send header `X-Api-Key` with a configured API key.",
        Name = "X-Api-Key",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "ApiKey" }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddOstraCrawlerCrawlTools();

var app = builder.Build();
app.Services.LogIfPrivateAddressesAllowed();
app.Services.LogIfLegacyRateLimitKey();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Ostra Crawler v1"));
}

app.UseOstraCrawlerForwardedHeaders(app.Configuration);
app.UseOstraCrawlerAuthentication();
app.UseOstraCrawlerRateLimiting();
app.UseOstraCrawlerAuthorization();

app.MapControllers();
app.MapOstraCrawlerMcp();
app.MapOstraCrawlerHealth();

await app.RunAsync();
