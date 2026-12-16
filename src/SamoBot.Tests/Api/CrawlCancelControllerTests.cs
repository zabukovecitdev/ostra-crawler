using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Time.Testing;
using SamoBot.Api.Controllers;
using SamoBot.Core.Domain;
using SamoBot.Core.Jobs;
using SamoBot.Tests.Fakes;

namespace SamoBot.Tests.Api;

public class CrawlCancelControllerTests
{
    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly CrawlCancelController _controller;

    public CrawlCancelControllerTests()
    {
        var service = new CrawlJobService(_jobs, new FakeUrlFrontier(), new FakeEventPublisher(), new FakeTimeProvider(TestData.Now), new CrawlLimits());
        _controller = new CrawlCancelController(service, _jobs);
    }

    [Fact]
    public async Task CancellingARunningCrawlAnswersNoContent()
    {
        var job = TestJobs.From(new CrawlSettings(), CrawlJobStatus.Running);
        _jobs.Add(job);

        (await _controller.Cancel(job.Token)).Should().BeOfType<NoContentResult>();
        _jobs.Saved.Should().ContainSingle().Which.Status.Should().Be(CrawlJobStatus.Cancelled);
    }

    [Fact]
    public async Task CancellingAnUnknownCrawlIsNotFound()
    {
        (await _controller.Cancel(Guid.NewGuid())).Should().BeAssignableTo<ObjectResult>().Which.StatusCode.Should().Be(404);
    }
}
