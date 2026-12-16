using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SamoBot.Api.Contracts;
using SamoBot.Api.Crawls;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;
using SamoBot.Core.Ports;

namespace SamoBot.Api.Controllers;

[ApiController]
[Route("api/v1/crawls")]
[Authorize]
public sealed class CrawlStatusController(CrawlProgressReader progress) : ControllerBase
{
    private const string RetryAfterSeconds = "2";
    private const string PagesName = "Pages";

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
            ? CrawlResultDto.From(pageLink, PageUrl(nameof(PagesController.GetMarkdown), pageLink.Id), PageUrl(nameof(PagesController.GetContent), pageLink.Id))
            : null;
    }

    private string PageUrl(string action, int id) => Url.Action(action, PagesName, new { id }) ?? string.Empty;
}
