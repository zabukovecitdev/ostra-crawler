using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using System.Security.Claims;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Api.Hosting;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Api;

public class CrawlStartTests
{
    private static readonly Guid Conversation = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly FakeUrlFrontier _frontier = new();
    private readonly CrawlStarter _starter;

    public CrawlStartTests()
    {
        var limits = new CrawlLimits { MaxUrlsPerJob = 777 };
        var service = new CrawlJobService(_jobs, _frontier, new FakeEventPublisher(), new FakeTimeProvider(TestData.Now), limits);
        _starter = new CrawlStarter(service, new CrawlStartLimiter(new RateLimitOptions { CrawlStartPermitsPerMinute = 1 }));
    }

    private Task<IResult> Start(CreateCrawlRequest request) =>
        CrawlHandlers.Start(request, new ClaimsPrincipal(), _starter, CancellationToken.None);

    private static CreateCrawlRequest Request(string url = "https://a.example/") =>
        new() { ConversationId = Conversation, Url = url };

    private static ValidationProblem Problem(IResult result) => result.Should().BeOfType<ValidationProblem>().Subject;

    [Fact]
    public async Task CreateReturns202WithTheTokenAndTheLocationOfTheStatusAction()
    {
        var result = await Start(Request());

        var accepted = result.Should().BeOfType<Accepted<CrawlStartedDto>>().Subject;
        var body = accepted.Value!;
        body.Status.Should().Be("running");
        body.Token.Should().NotBeEmpty();
        body.StatusUrl.Should().Be($"/api/v1/crawls/{body.Token}");
        accepted.Location.Should().Be(body.StatusUrl);
        _frontier.AddedSeeds.Should().NotBeEmpty();
    }

    [Fact]
    public async Task NewCrawlsTakeFromTheCrawlStartBucketButARepeatOfAnActiveCrawlDoesNot()
    {
        for (var i = 0; i < 3; i++)
        {
            (await Start(Request($"https://a.example/{i}"))).Should().BeOfType<Accepted<CrawlStartedDto>>();
        }

        var repeat = await Start(Request("https://a.example/0"));
        var limited = await Start(Request("https://a.example/new"));

        repeat.Should().BeOfType<Accepted<CrawlStartedDto>>();
        var problem = limited.Should().BeOfType<ResultExtensions.ProblemResult>().Subject;
        problem.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        problem.Problem.Detail.Should().Contain("retry in");
        _jobs.Saved.Should().HaveCount(3);
    }

    [Fact]
    public async Task CreateStoresASinglePageJobThatFollowsNoLinks()
    {
        await Start(Request());

        var job = _jobs.Saved.Should().ContainSingle().Subject;
        (job.Mode, job.Settings.MaxDepth).Should().Be(("page", 0));
    }

    [Theory]
    [InlineData("http://localhost/")]
    [InlineData("")]
    public async Task CreateReturns400ForAnInvalidUrl(string url)
    {
        var result = await Start(Request(url));

        Problem(result).ProblemDetails.Errors.Keys.Should().Equal("url");
        _jobs.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateCancelsTheJobItInsertedWhenStartingFails()
    {
        _frontier.AddSeedsFails = true;

        var act = () => Start(Request());

        await act.Should().ThrowAsync<InvalidOperationException>();
        _jobs.Saved.Should().ContainSingle().Which.Status.Should().Be(CrawlJobStatus.Cancelled);
    }
}
