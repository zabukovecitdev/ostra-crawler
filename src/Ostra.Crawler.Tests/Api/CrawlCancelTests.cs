using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Ostra.Crawler.Api.Contracts;
using Microsoft.Extensions.Time.Testing;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Api;

public class CrawlCancelTests
{
    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly CrawlJobService _service;

    public CrawlCancelTests()
    {
        _service = new CrawlJobService(_jobs, new FakeUrlFrontier(), new FakeEventPublisher(), new FakeTimeProvider(TestData.Now), new CrawlLimits());
    }

    private Task<IResult> Cancel(Guid token, string? caller = null) =>
        CrawlHandlers.Cancel(token, Caller(caller), _service, _jobs, CancellationToken.None);

    private static ClaimsPrincipal Caller(string? id) =>
        id is null ? new ClaimsPrincipal() : new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "test"));

    private CrawlJob AddOwned(string owner)
    {
        var job = new CrawlJob { Id = 9, Token = Guid.NewGuid(), OwnerUserId = owner, SeedUrls = ["https://a.example/"], AllowedHosts = ["a.example"] };
        job.Start(TestData.Now);
        _jobs.Add(job);
        return job;
    }

    [Fact]
    public async Task OnlyTheOwnerCanCancelACrawlOthersAreWaitingOn()
    {
        var job = AddOwned("agent-a");

        var other = await Cancel(job.Token, "agent-b");
        var owner = await Cancel(job.Token, "agent-a");

        other.Should().BeOfType<ResultExtensions.ProblemResult>().Which.StatusCode.Should().Be(403);
        owner.Should().BeOfType<NoContent>();
        _jobs.Saved.Should().ContainSingle().Which.Status.Should().Be(CrawlJobStatus.Cancelled);
    }

    [Fact]
    public async Task CancellingARunningCrawlAnswersNoContent()
    {
        var job = TestJobs.From(new CrawlSettings(), CrawlJobStatus.Running);
        _jobs.Add(job);

        (await Cancel(job.Token)).Should().BeOfType<NoContent>();
        _jobs.Saved.Should().ContainSingle().Which.Status.Should().Be(CrawlJobStatus.Cancelled);
    }

    [Fact]
    public async Task CancellingAnUnknownCrawlIsNotFound()
    {
        (await Cancel(Guid.NewGuid())).Should().BeOfType<ResultExtensions.ProblemResult>().Which.StatusCode.Should().Be(404);
    }
}
