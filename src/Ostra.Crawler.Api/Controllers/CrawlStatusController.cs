using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Api.Controllers;

[ApiController]
[Route("api/v1/crawls")]
[Authorize]
public sealed class CrawlStatusController(CrawlProgressReader progress) : ControllerBase
{
    private const string RetryAfterSeconds = "2";
    private const string ContentName = "CrawlContent";

    [HttpGet("{token:guid}")]
    public async Task<IActionResult> Get(Guid token, CancellationToken ct = default)
    {
        var read = await progress.Read(token, ct);
        if (read.IsFailed)
        {
            return read.ToProblem();
        }

        var (job, status, summary, pageLink) = read.Value;
        if (!status.Done)
        {
            Response.Headers[HeaderNames.RetryAfter] = RetryAfterSeconds;
        }

        var result = ResultOf(job, status, pageLink);
        return Ok(CrawlStatusDto.From(job, status, summary, result));
    }

    private CrawlResultDto? ResultOf(CrawlJob job, CrawlStatus status, JobLinkFacts? pageLink)
    {
        var done = job.Settings.Result == ResultKind.Page && status.Word == CrawlStatusService.Completed;
        return done && pageLink is not null
            ? CrawlResultDto.From(pageLink, Url.Action(nameof(CrawlContentController.Get), ContentName, new { token = job.Token }) ?? string.Empty)
            : null;
    }
}
