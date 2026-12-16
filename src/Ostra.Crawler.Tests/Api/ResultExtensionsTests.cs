using FluentAssertions;
using FluentResults;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Core.Content;
using Ostra.Crawler.Core.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ostra.Crawler.Tests.Api;

public class ResultExtensionsTests
{
    [Fact]
    public void AKnownErrorMapsToItsStatus()
    {
        new[]
        {
            (Result.Fail(new JobNotFoundError(3)).ToHttpResult().StatusCode, 404),
            (Result.Fail(new UnsupportedContentError("application/pdf")).ToHttpResult().StatusCode, 415),
            (Result.Fail(new CrawlConflictError()).ToHttpResult().StatusCode, 422),
            (Result.Fail(new PageSkippedError("empty")).ToHttpResult().StatusCode, 422)
        }.Should().AllSatisfy(pair => pair.Item1.Should().Be(pair.Item2));
    }

    [Fact]
    public async Task ATooManyRequestsErrorIsA429WithRetryAfter()
    {
        var problem = Result.Fail(new Ostra.Crawler.Core.Common.TooManyRequestsError("Cap reached.", 45)).ToHttpResult();
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.RequestServices = new Microsoft.Extensions.DependencyInjection.ServiceCollection().AddLogging().BuildServiceProvider();

        await problem.ExecuteAsync(context);

        problem.StatusCode.Should().Be(429);
        context.Response.Headers.RetryAfter.ToString().Should().Be("45");
    }

    [Fact]
    public void AnyOtherErrorIsAConflictWithEveryMessage()
    {
        var problem = Result.Fail("one").WithError("two").ToHttpResult();

        problem.StatusCode.Should().Be(409);
        problem.Problem.Detail.Should().Be("one two");
    }
}
