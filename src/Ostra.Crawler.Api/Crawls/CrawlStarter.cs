using FluentResults;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Hosting;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Crawls;

public sealed class CrawlStarter(CrawlJobService service, CrawlStartLimiter limiter)
{
    public async Task<Result<CrawlJob>> Start(CreateCrawlRequest request, string? owner, CancellationToken ct)
    {
        var input = CrawlRequestMapper.ToNewJob(request, owner);
        if (input.IsFailed)
        {
            return input.ToResult<CrawlJob>();
        }

        var key = CrawlKey.For(request.ConversationId.GetValueOrDefault(), request.Url);
        return await service.CreateAndStart(input.Value, key, limiter, ct);
    }

    public static bool IsInvalidRequest(ResultBase failure) =>
        failure.Errors.Any(error => error.Metadata.ContainsKey(CrawlRequestMapper.FieldKey));
}
