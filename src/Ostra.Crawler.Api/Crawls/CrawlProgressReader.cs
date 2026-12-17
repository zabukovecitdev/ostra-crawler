using FluentResults;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Api.Crawls;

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
        var status = CrawlStatusService.Describe(job, pageLink);
        return Result.Ok(new CrawlProgress(job, status, summaries.GetValueOrDefault(job.Id) ?? JobLinkSummary.Empty, pageLink));
    }
}
