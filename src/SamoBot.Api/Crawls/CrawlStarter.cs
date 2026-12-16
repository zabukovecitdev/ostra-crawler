using FluentResults;
using SamoBot.Api.Contracts;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;

namespace SamoBot.Api.Crawls;

public sealed class CrawlStarter(CrawlJobService service, CrawlPresetOptions presets, CrawlLimits limits)
{
    public async Task<Result<CrawlJob>> Start(CreateCrawlRequest request, string? owner, CancellationToken ct)
    {
        var input = CrawlRequestMapper.ToNewJob(request, owner, presets, limits);
        if (input.IsFailed)
        {
            return input.ToResult<CrawlJob>();
        }

        var key = CrawlKey.For(request.ConversationId.GetValueOrDefault(), request.Url);
        return await service.CreateAndStart(input.Value, key, ct);
    }

    public static bool IsInvalidRequest(ResultBase failure) =>
        failure.Errors.Any(error => error.Metadata.ContainsKey(CrawlRequestMapper.FieldKey));
}
