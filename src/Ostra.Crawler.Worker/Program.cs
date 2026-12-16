using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Ostra.Crawler.Adapters;
using Ostra.Crawler.Adapters.Http;
using Ostra.Crawler.Core;
using Ostra.Crawler.Core.Crawling;
using Ostra.Crawler.Core.Indexing;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Parsing;
using Ostra.Crawler.Hosting;
using Ostra.Crawler.Worker;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOstraCrawlerCore();
builder.Services.AddOstraCrawlerAdapters(builder.Configuration);
builder.Services.AddSingleton<LoopHeartbeats>();
builder.Services.AddOstraCrawlerHealth().AddCheck<LoopHeartbeatCheck>("loops", tags: [HealthExtensions.LiveTag]);

builder.Services.AddHostedService<PollingWorker<CrawlBatchHandler>>();
builder.Services.AddHostedService<PollingWorker<ParseBatchHandler>>();
builder.Services.AddHostedService<PollingWorker<IndexBatchHandler>>();
builder.Services.AddHostedService<PollingWorker<JobCompletionHandler>>();

var app = builder.Build();
app.Services.LogIfPrivateAddressesAllowed();
app.MapOstraCrawlerHealth();
await app.RunAsync();
