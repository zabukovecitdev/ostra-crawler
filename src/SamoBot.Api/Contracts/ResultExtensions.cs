using FluentResults;
using Microsoft.AspNetCore.Mvc;
using SamoBot.Core.Common;
using SamoBot.Core.Content;
using SamoBot.Core.Jobs;

namespace SamoBot.Api.Contracts;

public static class ResultExtensions
{
    private sealed record Rule(Type ErrorType, int Status, string Title);

    private static readonly Rule[] Rules =
    [
        new(typeof(NotFoundError), StatusCodes.Status404NotFound, "Not found."),
        new(typeof(ArchiveForbiddenError), StatusCodes.Status403Forbidden, "Stored copy not available."),
        new(typeof(CrawlConflictError), StatusCodes.Status422UnprocessableEntity, "Conversation conflict."),
        new(typeof(UnsupportedContentError), StatusCodes.Status415UnsupportedMediaType, "Content type not supported."),
        new(typeof(PageSkippedError), StatusCodes.Status422UnprocessableEntity, "Page skipped.")
    ];

    private static readonly Rule Fallback = new(typeof(IError), StatusCodes.Status409Conflict, "Action not allowed.");

    public static IActionResult ToActionResult<T>(this Result<T> result) =>
        result.IsSuccess ? new OkObjectResult(result.Value) : result.ToProblem();

    public static ObjectResult ToProblem(this ResultBase failure)
    {
        var rule = Rules.FirstOrDefault(candidate => failure.Errors.Any(error => candidate.ErrorType.IsInstanceOfType(error))) ?? Fallback;
        var detail = string.Join(" ", failure.Errors.Select(error => error.Message));
        var problem = new ProblemDetails { Status = rule.Status, Title = rule.Title, Detail = detail };
        return new ObjectResult(problem) { StatusCode = rule.Status };
    }
}
