using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SamoBot.Api.Contracts;
using SamoBot.Core.Content;

namespace SamoBot.Api.Controllers;

[ApiController]
[Route("api/v1/crawls")]
[Authorize]
public sealed class CrawlContentController(CrawlContentService content) : ControllerBase
{
    [HttpGet("{token:guid}/content")]
    public async Task<IActionResult> Get(
        Guid token,
        [FromQuery] int cursor = 0,
        [FromQuery] int limit = CrawlContentService.DefaultLimit,
        CancellationToken ct = default)
    {
        var page = await content.Read(token, Math.Max(cursor, 0), Math.Clamp(limit, 1, CrawlContentService.MaxLimit), ct);
        return page.ToActionResult();
    }
}
