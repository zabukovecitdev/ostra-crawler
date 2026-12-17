using System.Globalization;
using FluentResults;
using Microsoft.AspNetCore.Mvc;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Contracts;

public static class ResultExtensions
{
    private sealed record Rule(Type ErrorType, int Status, string Title);

    private static readonly Rule[] Rules =
    [
        new(typeof(NotFoundError), StatusCodes.Status404NotFound, "Not found."),
        new(typeof(ArchiveForbiddenError), StatusCodes.Status403Forbidden, "Stored copy not available."),
        new(typeof(TooManyRequestsError), StatusCodes.Status429TooManyRequests, "Too many requests."),
        new(typeof(CrawlConflictError), StatusCodes.Status422UnprocessableEntity, "Conversation conflict."),
        new(typeof(UnsupportedContentError), StatusCodes.Status415UnsupportedMediaType, "Content type not supported."),
        new(typeof(PageSkippedError), StatusCodes.Status422UnprocessableEntity, "Page skipped.")
    ];

    private static readonly Rule Fallback = new(typeof(IError), StatusCodes.Status409Conflict, "Action not allowed.");

    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess ? TypedResults.Ok(result.Value) : ((ResultBase)result).ToHttpResult();

    public static ProblemResult ToHttpResult(this ResultBase failure)
    {
        var rule = Rules.FirstOrDefault(candidate => failure.Errors.Any(error => candidate.ErrorType.IsInstanceOfType(error))) ?? Fallback;
        var detail = string.Join(" ", failure.Errors.Select(error => error.Message));
        var problem = new ProblemDetails { Status = rule.Status, Title = rule.Title, Detail = detail };
        var retryAfter = failure.Errors.OfType<TooManyRequestsError>().Select(error => error.RetryAfterSeconds).DefaultIfEmpty(0).Max();
        return new ProblemResult(problem, retryAfter);
    }

    public sealed class ProblemResult(ProblemDetails problem, int retryAfterSeconds) : IResult
    {
        public int StatusCode => problem.Status.GetValueOrDefault();

        public ProblemDetails Problem => problem;

        public Task ExecuteAsync(HttpContext httpContext)
        {
            if (retryAfterSeconds > 0)
            {
                httpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
            }

            return TypedResults.Problem(problem).ExecuteAsync(httpContext);
        }
    }
}
