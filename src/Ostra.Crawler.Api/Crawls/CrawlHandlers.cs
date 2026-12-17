using System.Security.Claims;
using FluentResults;
using Microsoft.Net.Http.Headers;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Ports;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Ostra.Crawler.Api.Crawls;

public static class CrawlHandlers
{
    private const string RetryAfterSeconds = "2";

    public static async Task<IResult> Start(CreateCrawlRequest request, ClaimsPrincipal user, CrawlStarter starter, CancellationToken ct)
    {
        var owner = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var created = await starter.Start(request, owner, ct);
        if (created.IsFailed)
        {
            return CrawlStarter.IsInvalidRequest(created) ? Invalid(created.Errors) : created.ToHttpResult();
        }

        var (job, cached) = created.Value;
        var statusUrl = CrawlRoutes.Status(job.Token);
        var word = CrawlStatusService.Describe(job, null).Word;
        return TypedResults.Accepted(statusUrl, new CrawlStartedDto(job.Token, job.Id, word, statusUrl, cached));
    }

    public static async Task<IResult> Status(Guid token, HttpResponse response, CrawlProgressReader progress, CancellationToken ct)
    {
        var read = await progress.Read(token, ct);
        if (read.IsFailed)
        {
            return read.ToHttpResult();
        }

        var (job, status, summary, pageLink) = read.Value;
        if (!status.Done)
        {
            response.Headers[HeaderNames.RetryAfter] = RetryAfterSeconds;
        }

        return TypedResults.Ok(CrawlStatusDto.From(job, status, summary, ResultOf(job, status, pageLink)));
    }

    public static async Task<IResult> Content(Guid token, CrawlContentService content, CancellationToken ct, int cursor = 0, int limit = CrawlContentService.DefaultLimit)
    {
        var page = await content.Read(token, Math.Max(cursor, 0), Math.Clamp(limit, 1, CrawlContentService.MaxLimit), ct);
        return page.ToHttpResult();
    }

    public static async Task<IResult> Cancel(Guid token, ClaimsPrincipal user, CrawlJobService service, ICrawlJobRepository jobs, CancellationToken ct)
    {
        var job = await jobs.FindByToken(token, ct);
        if (job.IsFailed)
        {
            return job.ToHttpResult();
        }

        var cancelled = await service.CancelAsOwner(job.Value, user.FindFirst(ClaimTypes.NameIdentifier)?.Value, ct);
        return cancelled.IsSuccess ? TypedResults.NoContent() : cancelled.ToHttpResult();
    }

    private static ValidationProblem Invalid(IEnumerable<IError> errors)
    {
        var byField = errors
            .GroupBy(error => (string)error.Metadata[CrawlRequestMapper.FieldKey], error => error.Message)
            .ToDictionary(group => group.Key, group => group.ToArray());
        return TypedResults.ValidationProblem(byField);
    }

    private static CrawlResultDto? ResultOf(CrawlJob job, CrawlStatus status, JobLinkFacts? pageLink)
    {
        var done = job.Settings.Result == ResultKind.Page && status.Word == CrawlStatusService.Completed;
        return done && pageLink is not null ? CrawlResultDto.From(pageLink, CrawlRoutes.Content(job.Token)) : null;
    }
}
