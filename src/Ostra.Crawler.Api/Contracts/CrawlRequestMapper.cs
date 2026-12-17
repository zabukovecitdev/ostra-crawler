using FluentResults;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;

namespace Ostra.Crawler.Api.Contracts;

public static class CrawlRequestMapper
{
    public const string FieldKey = "field";
    public const string UrlField = "url";
    public const string ConversationField = "conversationId";

    public static Result<NewCrawlJob> ToNewJob(CreateCrawlRequest request, string? owner)
    {
        var problems = ConversationProblems(request.ConversationId).Concat(UrlProblems(request.Url)).ToList();
        return problems.Count > 0
            ? Result.Fail<NewCrawlJob>(problems)
            : Result.Ok(new NewCrawlJob(owner, [request.Url], request.RenderJs ?? false, CrawlJob.PageMode, CrawlSettings.SinglePage));
    }

    private static IEnumerable<IError> ConversationProblems(Guid? conversationId) =>
        conversationId.GetValueOrDefault() == Guid.Empty ? [Problem(ConversationField, "The conversationId is required and must be a UUID.")] : [];

    private static IEnumerable<IError> UrlProblems(string url) =>
        SeedUrlValidator.Validate([url]).Select(message => Problem(UrlField, message));

    private static Error Problem(string field, string message) => new Error(message).WithMetadata(FieldKey, field);
}
