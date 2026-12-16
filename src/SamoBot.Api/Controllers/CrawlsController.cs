using System.Security.Claims;
using FluentResults;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SamoBot.Api.Hosting;
using SamoBot.Api.Contracts;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;
using SamoBot.Core.Ports;

namespace SamoBot.Api.Controllers;

[ApiController]
[Route("api/v1/crawls")]
[Authorize]
public sealed class CrawlsController(
    CrawlJobService service,
    ICrawlJobRepository jobs,
    CrawlPresetOptions presets,
    CrawlLimits limits) : ControllerBase
{
    private const string StatusController = "CrawlStatus";

    [HttpPost]
    [EnableRateLimiting(RateLimitingExtensions.CrawlStartPolicy)]
    public async Task<IActionResult> Create([FromBody] CreateCrawlRequest request, CancellationToken ct = default)
    {
        var owner = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var input = CrawlRequestMapper.ToNewJob(request, owner, presets, limits);
        if (input.IsFailed)
        {
            return Invalid(input.Errors);
        }

        var created = await service.CreateAndStart(input.Value, CrawlKey.For(request.ConversationId.GetValueOrDefault(), request.Url), ct);
        return created.IsFailed ? created.ToProblem() : Started(created.Value);
    }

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

    private AcceptedAtActionResult Started(CrawlJob job)
    {
        var route = new { token = job.Token };
        var statusUrl = Url.Action(nameof(CrawlStatusController.Get), StatusController, route) ?? string.Empty;
        var word = CrawlStatusService.Describe(job, null, CrawlStatusService.SeedingOf(job)).Word;
        return AcceptedAtAction(nameof(CrawlStatusController.Get), StatusController, route, new CrawlStartedDto(job.Token, job.Id, job.Mode, word, statusUrl));
    }

    private BadRequestObjectResult Invalid(IEnumerable<IError> errors)
    {
        var byField = errors
            .GroupBy(error => (string)error.Metadata[CrawlRequestMapper.FieldKey], error => error.Message)
            .ToDictionary(group => group.Key, group => group.ToArray());
        return BadRequest(new ValidationProblemDetails(byField));
    }
}
