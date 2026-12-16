using FluentResults;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;
using SamoBot.Core.Ports;

namespace SamoBot.Api.Crawls;

public sealed record CrawlProgress(CrawlJob Job, CrawlStatus Status, JobLinkSummary Links, JobLinkFacts? PageLink);

public sealed class CrawlProgressReader(ICrawlJobRepository jobs, IJobLinkReader links)
{
    public async Task<Result<CrawlProgress>> Read(Guid token, CancellationToken ct)
    {
        var found = await jobs.FindByToken(token, ct);
        if (found.IsFailed)
        {
            return found.ToResult<CrawlProgress>();
        }

        var job = found.Value;
        var summaries = await links.Summarize([job.Id], ct);
        var pageLink = await links.FinalLink(job, ct);
        var status = CrawlStatusService.Describe(job, pageLink, CrawlStatusService.SeedingOf(job));
        return Result.Ok(new CrawlProgress(job, status, summaries.GetValueOrDefault(job.Id) ?? JobLinkSummary.Empty, pageLink));
    }
}
