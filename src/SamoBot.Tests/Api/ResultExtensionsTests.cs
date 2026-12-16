using FluentAssertions;
using FluentResults;
using SamoBot.Api.Contracts;
using SamoBot.Core.Content;
using SamoBot.Core.Jobs;
using Xunit;

namespace SamoBot.Tests.Api;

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
    public void AnyOtherErrorIsAConflictWithEveryMessage()
    {
        var problem = Result.Fail("one").WithError("two").ToProblem();

        problem.StatusCode.Should().Be(409);
        problem.Value.Should().BeOfType<Microsoft.AspNetCore.Mvc.ProblemDetails>().Which.Detail.Should().Be("one two");
    }
}
