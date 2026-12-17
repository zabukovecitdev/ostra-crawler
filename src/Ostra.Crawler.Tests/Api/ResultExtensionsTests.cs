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
            (Result.Fail(new JobNotFoundError(3)).ToProblem().StatusCode, 404),
            (Result.Fail(new UnsupportedContentError("application/pdf")).ToProblem().StatusCode, 415),
            (Result.Fail(new CrawlConflictError()).ToProblem().StatusCode, 422),
            (Result.Fail(new PageSkippedError("empty")).ToProblem().StatusCode, 422)
        }.Should().AllSatisfy(pair => pair.Item1.Should().Be(pair.Item2));
    }

    [Fact]
    public async Task ATooManyRequestsErrorIsA429WithRetryAfter()
    {
        var problem = Result.Fail(new Ostra.Crawler.Core.Common.TooManyRequestsError("Cap reached.", 45)).ToProblem();
        var context = new Microsoft.AspNetCore.Mvc.ActionContext(
            new Microsoft.AspNetCore.Http.DefaultHttpContext(),
            new Microsoft.AspNetCore.Routing.RouteData(),
            new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        context.HttpContext.Response.Body = new MemoryStream();
        context.HttpContext.RequestServices = new Microsoft.Extensions.DependencyInjection.ServiceCollection()
            .AddLogging().AddMvc().Services.BuildServiceProvider();

        await problem.ExecuteResultAsync(context);

        problem.StatusCode.Should().Be(429);
        context.HttpContext.Response.Headers.RetryAfter.ToString().Should().Be("45");
    }

    [Fact]
    public void AnyOtherErrorIsAConflictWithEveryMessage()
    {
        var problem = Result.Fail("one").WithError("two").ToProblem();

        problem.StatusCode.Should().Be(409);
        problem.Value.Should().BeOfType<Microsoft.AspNetCore.Mvc.ProblemDetails>().Which.Detail.Should().Be("one two");
    }
}
