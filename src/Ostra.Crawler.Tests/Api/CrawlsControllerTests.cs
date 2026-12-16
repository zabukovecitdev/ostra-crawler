using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Controllers;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Api;

public class CrawlsControllerTests
{
    private static readonly Guid Conversation = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private const string StatusPath = "/CrawlStatus/Get/";

    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly FakeUrlFrontier _frontier = new();
    private readonly CrawlsController _controller;

    public CrawlsControllerTests()
    {
        var limits = new CrawlLimits { MaxUrlsPerJob = 777 };
        var service = new CrawlJobService(_jobs, _frontier, new FakeEventPublisher(), new FakeTimeProvider(TestData.Now), limits);
        _controller = new CrawlsController(new CrawlStarter(service));
        Wire(_controller);
    }

    private static void Wire(ControllerBase controller)
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        controller.Url = new FakeUrlHelper(controller.ControllerContext);
    }

    private static CreateCrawlRequest Request(string url = "https://a.example/") =>
        new() { ConversationId = Conversation, Url = url };

    private static ValidationProblemDetails Problem(IActionResult result) =>
        result.Should().BeOfType<BadRequestObjectResult>().Which.Value.Should().BeOfType<ValidationProblemDetails>().Subject;

    [Fact]
    public async Task CreateReturns202WithTheTokenAndTheLocationOfTheStatusAction()
    {
        var result = await _controller.Create(Request());

        var accepted = result.Should().BeOfType<AcceptedAtActionResult>().Subject;
        var body = accepted.Value.Should().BeOfType<CrawlStartedDto>().Subject;
        body.Status.Should().Be("running");
        body.Token.Should().NotBeEmpty();
        body.StatusUrl.Should().Be($"{StatusPath}{body.Token}");
        (accepted.ActionName, accepted.ControllerName).Should().Be(("Get", "CrawlStatus"));
        _frontier.AddedSeeds.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreateStoresASinglePageJobThatFollowsNoLinks()
    {
        await _controller.Create(Request());

        var job = _jobs.Saved.Should().ContainSingle().Subject;
        (job.Mode, job.Settings.MaxDepth).Should().Be(("page", 0));
    }

    [Theory]
    [InlineData("http://localhost/")]
    [InlineData("")]
    public async Task CreateReturns400ForAnInvalidUrl(string url)
    {
        var result = await _controller.Create(Request(url));

        Problem(result).Errors.Keys.Should().Equal("url");
        _jobs.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateCancelsTheJobItInsertedWhenStartingFails()
    {
        _frontier.AddSeedsFails = true;

        var act = () => _controller.Create(Request());

        await act.Should().ThrowAsync<InvalidOperationException>();
        _jobs.Saved.Should().ContainSingle().Which.Status.Should().Be(CrawlJobStatus.Cancelled);
    }
}
