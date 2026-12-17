using FluentResults;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Hosting;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Crawls;

public sealed class CrawlStarter(CrawlJobService service, CrawlStartLimiter limiter)
{
    public async Task<Result<StartedCrawl>> Start(CreateCrawlRequest request, string? owner, CancellationToken ct)
    {
        var input = CrawlRequestMapper.ToPageRequest(request, owner);
        return input.IsFailed ? input.ToResult<StartedCrawl>() : await service.CreateAndStart(input.Value, limiter, ct);
    }

    public static bool IsInvalidRequest(ResultBase failure) =>
        failure.Errors.Any(error => error.Metadata.ContainsKey(CrawlRequestMapper.FieldKey));
}
