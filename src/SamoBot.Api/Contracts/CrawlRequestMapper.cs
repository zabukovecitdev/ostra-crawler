using FluentResults;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;

namespace SamoBot.Api.Contracts;

public static class CrawlRequestMapper
{
    public const string FieldKey = "field";
    public const string ScopeField = "scope";
    public const string UrlField = "url";
    public const string ConversationField = "conversationId";
    public const string LinkLimitField = "linkLimit";

    public static Result<NewCrawlJob> ToNewJob(CreateCrawlRequest request, string? owner, CrawlLimits limits)
    {
        var known = CrawlScopes.TryGetDefaults(request.Scope, out var defaults);
        var scope = request.Scope.Trim().ToLowerInvariant();
        var problems = ConversationProblems(request.ConversationId)
            .Concat(UrlProblems(request.Url))
            .Concat(known ? LinkLimitProblems(request.LinkLimit, scope, limits) : ScopeProblems())
            .ToList();
        if (!known || problems.Count > 0)
        {
            return Result.Fail<NewCrawlJob>(problems);
        }

        var settings = request.LinkLimit is { } linkLimit ? defaults! with { MaxUrls = linkLimit } : defaults!;
        return Result.Ok(new NewCrawlJob(owner, [request.Url], request.RenderJs ?? false, scope, settings));
    }

    private static IEnumerable<IError> ConversationProblems(Guid? conversationId) =>
        conversationId.GetValueOrDefault() == Guid.Empty ? [Problem(ConversationField, "The conversationId is required and must be a UUID.")] : [];

    private static IEnumerable<IError> UrlProblems(string url) =>
        SeedUrlValidator.Validate([url]).Select(message => Problem(UrlField, message));

    private static IEnumerable<IError> ScopeProblems() =>
        [Problem(ScopeField, $"The scope must be one of: {string.Join(", ", CrawlScopes.Names)}.")];

    private static IEnumerable<IError> LinkLimitProblems(int? linkLimit, string scope, CrawlLimits limits)
    {
        if (linkLimit is not { } value)
        {
            yield break;
        }

        if (!CrawlScopes.AllowsLinkLimit(scope))
        {
            yield return Problem(LinkLimitField, $"The {LinkLimitField} cannot be changed in the {scope} scope.");
        }
        else if (RangeProblems.Of(LinkLimitField, value, 1, limits.MaxLinkLimit) is { } range)
        {
            yield return Problem(LinkLimitField, range);
        }
    }

    private static Error Problem(string field, string message) => new Error(message).WithMetadata(FieldKey, field);
}
