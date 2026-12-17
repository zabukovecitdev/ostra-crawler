using System.Security.Claims;
using FluentResults;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ostra.Crawler.Api.Hosting;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Api.Controllers;

[ApiController]
[Route("api/v1/crawls")]
[Authorize]
public sealed class CrawlsController(CrawlStarter starter) : ControllerBase
{
    private const string StatusController = "CrawlStatus";

    [HttpPost]
    [EnableRateLimiting(RateLimitingExtensions.CrawlStartPolicy)]
    public async Task<IActionResult> Create([FromBody] CreateCrawlRequest request, CancellationToken ct = default)
    {
        var owner = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var created = await starter.Start(request, owner, ct);
        if (created.IsSuccess)
        {
            return Started(created.Value);
        }

        return CrawlStarter.IsInvalidRequest(created) ? Invalid(created.Errors) : created.ToProblem();
    }

    private AcceptedAtActionResult Started(CrawlJob job)
    {
        var route = new { token = job.Token };
        var statusUrl = Url.Action(nameof(CrawlStatusController.Get), StatusController, route) ?? string.Empty;
        var word = CrawlStatusService.Describe(job, null).Word;
        return AcceptedAtAction(nameof(CrawlStatusController.Get), StatusController, route, new CrawlStartedDto(job.Token, job.Id, word, statusUrl));
    }

    private BadRequestObjectResult Invalid(IEnumerable<IError> errors)
    {
        var byField = errors
            .GroupBy(error => (string)error.Metadata[CrawlRequestMapper.FieldKey], error => error.Message)
            .ToDictionary(group => group.Key, group => group.ToArray());
        return BadRequest(new ValidationProblemDetails(byField));
    }
}
