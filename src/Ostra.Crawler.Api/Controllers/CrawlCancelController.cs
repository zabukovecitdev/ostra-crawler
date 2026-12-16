using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Api.Controllers;

[ApiController]
[Route("api/v1/crawls")]
[Authorize]
public sealed class CrawlCancelController(CrawlJobService service, ICrawlJobRepository jobs) : ControllerBase
{
    [HttpDelete("{token:guid}")]
    public async Task<IActionResult> Cancel(Guid token, CancellationToken ct = default)
    {
        var job = await jobs.FindByToken(token, ct);
        if (job.IsFailed)
        {
            return job.ToProblem();
        }

        var cancelled = await service.Cancel(job.Value.Id, ct);
        return cancelled.IsSuccess ? NoContent() : cancelled.ToProblem();
    }
}
