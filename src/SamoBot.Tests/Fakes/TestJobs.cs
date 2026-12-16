using SamoBot.Core.Domain;

namespace SamoBot.Tests.Fakes;

public static class TestJobs
{
    public static NewCrawlJob Custom(string? owner, IReadOnlyList<string> seeds, int? maxDepth, int? maxUrls, bool useJsRendering) =>
        new(owner, seeds, useJsRendering, CrawlJob.LegacyMode, new CrawlSettings { MaxDepth = maxDepth, MaxUrls = maxUrls });

    public static CrawlJob From(CrawlSettings settings, CrawlJobStatus status = CrawlJobStatus.Pending, string mode = CrawlJob.LegacyMode, int? sitemapUrls = null)
    {
        var job = new CrawlJob
        {
            Id = 5,
            Token = Guid.NewGuid(),
            Mode = mode,
            SeedUrls = ["https://a.example/"],
            AllowedHosts = ["a.example"],
            Settings = settings,
            CreatedAt = TestData.Now,
            SitemapSeededAt = sitemapUrls is null ? null : TestData.Now,
            SitemapUrlCount = sitemapUrls
        };
        Move(job, status);
        return job;
    }

    private static void Move(CrawlJob job, CrawlJobStatus status)
    {
        switch (status)
        {
            case CrawlJobStatus.Draft:
                typeof(CrawlJob).GetProperty(nameof(CrawlJob.Status))!.SetValue(job, CrawlJobStatus.Draft);
                break;
            case CrawlJobStatus.Running:
                job.Start(TestData.Now);
                break;
            case CrawlJobStatus.Paused:
                job.Start(TestData.Now);
                job.Pause(TestData.Now);
                break;
            case CrawlJobStatus.Completed:
                job.Complete(TestData.Now);
                break;
            case CrawlJobStatus.Cancelled:
                job.Cancel(TestData.Now);
                break;
        }
    }
}
