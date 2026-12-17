using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ostra.Crawler.Api.Contracts;
using Ostra.Crawler.Api.Controllers;
using Ostra.Crawler.Api.Crawls;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Tests.Fakes;

namespace Ostra.Crawler.Tests.Api;

public class CrawlStatusControllerTests
{
    private const int Ceiling = 777;

    private readonly FakeCrawlJobRepository _jobs = new();
    private readonly FakeJobLinkReader _links = new();
    private readonly CrawlStatusController _status;

    public CrawlStatusControllerTests()
    {
        _status = new CrawlStatusController(new CrawlProgressReader(_jobs, _links))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        _status.Url = new FakeUrlHelper(_status.ControllerContext);
    }

    private CrawlJob AddJob(string mode, CrawlJobStatus status, int? maxUrls = null)
    {
        var preset = TestPresets.Settings(mode);
        var settings = preset with { MaxUrls = maxUrls ?? preset.MaxUrls ?? Ceiling };
        var job = TestJobs.From(settings, status, mode);
        _jobs.Add(job);
        return job;
    }

    private async Task<CrawlStatusDto> Status(CrawlJob job)
    {
        var result = await _status.Get(job.Token);
        return result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<CrawlStatusDto>().Subject;
    }

    private string RetryAfter => _status.Response.Headers.RetryAfter.ToString();

    [Fact]
    public async Task GetOfAnUnknownTokenReturns404() =>
        (await _status.Get(Guid.NewGuid())).Should().BeAssignableTo<ObjectResult>().Which.StatusCode.Should().Be(StatusCodes.Status404NotFound);

    [Fact]
    public async Task GetOfARunningJobReturns200WithRetryAfter()
    {
        var job = AddJob("spider", CrawlJobStatus.Running, maxUrls: 500);

        var body = await Status(job);

        (body.Status, body.Done, body.Limit, body.JobId).Should().Be(("running", false, 500, 5));
        RetryAfter.Should().Be("2");
    }

    [Fact]
    public async Task GetCarriesTheSettingsOfTheJobAsStringsAndNumbers()
    {
        var job = AddJob("site", CrawlJobStatus.Running);

        var body = await Status(job);

        body.Settings.Should().Be(new CrawlSettingsDto(null, Ceiling, 5, false, "wwwvariant", "progress"));
    }

    [Fact]
    public async Task GetOfAPausedJobIsStillRunningAndPolled()
    {
        var body = await Status(AddJob("spider", CrawlJobStatus.Paused));

        (body.Status, body.Done).Should().Be(("running", false));
        RetryAfter.Should().Be("2");
    }

    [Fact]
    public async Task GetOfACancelledJobIsDoneWithoutRetryAfter()
    {
        var body = await Status(AddJob("spider", CrawlJobStatus.Cancelled));

        (body.Status, body.Done, body.Error).Should().Be(("cancelled", true, (string?)null));
        _status.Response.Headers.ContainsKey("Retry-After").Should().BeFalse();
    }

    [Fact]
    public async Task GetOfACancelledPageJobSaysItWasCancelled()
    {
        var body = await Status(AddJob("page", CrawlJobStatus.Cancelled));

        (body.Status, body.Done, body.Error).Should().Be(("cancelled", true, "The crawl was cancelled"));
    }

    [Fact]
    public async Task GetOfAJobWithAUrlCapReportsItAsTheLimitWhateverItsMode()
    {
        var job = AddJob("site", CrawlJobStatus.Running, maxUrls: 50_000);

        (await Status(job)).Limit.Should().Be(50_000);
    }

    [Fact]
    public async Task GetOfAJobThatShowsAPageResultHasNoLimit()
    {
        var job = AddJob("page", CrawlJobStatus.Running);

        (await Status(job)).Limit.Should().BeNull();
    }

    [Fact]
    public async Task GetOfACompletedSiteJobCarriesItsLimitAndHasNoRetryAfter()
    {
        var job = AddJob("site", CrawlJobStatus.Completed);

        var body = await Status(job);

        (body.Status, body.Done, body.Limit, body.Result).Should().Be(("completed", true, (int?)Ceiling, (CrawlResultDto?)null));
        _status.Response.Headers.ContainsKey("Retry-After").Should().BeFalse();
    }

    [Fact]
    public async Task GetOfACompletedPageJobCarriesItsResultWithTheUrlsOfTheTwoPageActions()
    {
        var job = AddJob("page", CrawlJobStatus.Completed);
        _links.Links.Add(new JobLinkFacts { Id = 31, Url = "https://a.example/", State = LinkState.Indexed, StatusCode = 200, Title = "Home" });

        var body = await Status(job);

        var content = FakeUrlHelper.Path("CrawlContent", "Get", new { token = job.Token });
        body.Result.Should().Be(new CrawlResultDto(31, "https://a.example/", "Home", 200, true, null, content));
        body.Error.Should().BeNull();
    }

    [Theory]
    [InlineData(LinkState.Parsing)]
    [InlineData(LinkState.Indexing)]
    public async Task GetOfACompletedPageJobWhoseLinkIsStillBeingIndexedIsNotDoneAndHasNoResult(LinkState state)
    {
        var job = AddJob("page", CrawlJobStatus.Completed);
        _links.Links.Add(new JobLinkFacts { Id = 31, Url = "https://a.example/", State = state, StatusCode = 200 });

        var body = await Status(job);

        (body.Status, body.Done, body.Result, body.Error).Should().Be(("running", false, (CrawlResultDto?)null, (string?)null));
        RetryAfter.Should().Be("2");
    }

    [Fact]
    public async Task GetOfACompletedSiteJobWhoseOnlyLinkRedirectedElsewhereSaysSo()
    {
        var job = AddJob("site", CrawlJobStatus.Completed);
        _links.Links.Add(new JobLinkFacts { Id = 31, Url = "https://a.example/", State = LinkState.Skipped, FailReason = "redirect", StatusCode = 301 });

        var body = await Status(job);

        (body.Status, body.Done, body.Result, body.Error).Should().Be(("completed", true, (CrawlResultDto?)null, LinkReasons.OffSiteRedirect));
    }

    [Fact]
    public async Task GetOfACompletedSiteJobWithSeveralLinksHasNoError()
    {
        var job = AddJob("site", CrawlJobStatus.Completed);
        _links.Links.Add(new JobLinkFacts { Id = 31, Url = "https://a.example/", State = LinkState.Skipped, FailReason = "redirect", StatusCode = 301 });
        _links.Links.Add(new JobLinkFacts { Id = 32, Url = "https://www.a.example/", State = LinkState.Indexed, StatusCode = 200 });

        (await Status(job)).Error.Should().BeNull();
    }

    [Fact]
    public async Task GetOfACompletedSiteJobWithADepthOfZeroNeverShowsAPageAsTheResult()
    {
        var settings = TestPresets.Settings("site") with { MaxDepth = 0, MaxUrls = Ceiling };
        var job = TestJobs.From(settings, CrawlJobStatus.Completed, "site");
        _jobs.Add(job);
        _links.Links.Add(new JobLinkFacts { Id = 31, Url = "https://a.example/", State = LinkState.Indexed, StatusCode = 200 });
        _links.Links.Add(new JobLinkFacts { Id = 32, Url = "https://a.example/b", State = LinkState.Indexed, StatusCode = 200 });

        var body = await Status(job);

        (body.Status, body.Result).Should().Be(("completed", (CrawlResultDto?)null));
    }

    [Fact]
    public async Task GetOfACompletedPageJobWithNoStoredPageIsFailedWithTheReason()
    {
        var job = AddJob("page", CrawlJobStatus.Completed);
        _links.Links.Add(new JobLinkFacts { Id = 31, Url = "https://a.example/", State = LinkState.Skipped, FailReason = "robots" });

        var body = await Status(job);

        (body.Status, body.Done, body.Result, body.Error).Should().Be(("failed", true, (CrawlResultDto?)null, "robots.txt disallows this page"));
    }

    [Fact]
    public async Task GetCountsTheLinksOfTheJob()
    {
        var job = AddJob("spider", CrawlJobStatus.Running);
        var counts = new Dictionary<LinkState, int>
        {
            [LinkState.Queued] = 4, [LinkState.Fetching] = 1, [LinkState.Indexed] = 3, [LinkState.NotIndexed] = 1, [LinkState.Failed] = 2, [LinkState.Skipped] = 1
        };
        _links.Summaries[5] = new JobLinkSummary(counts, []);

        (await Status(job)).Counts.Should().Be(new CrawlCountsDto(12, 7, 4, 3, 2, 1));
    }
}
