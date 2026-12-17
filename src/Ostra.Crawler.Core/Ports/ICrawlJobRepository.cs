using FluentResults;
using Ostra.Crawler.Core.Domain;

namespace Ostra.Crawler.Core.Ports;

public interface ICrawlJobRepository
{
    Task<Result<CrawlJob>> Find(int id, CancellationToken ct);

    Task<Result<CrawlJob>> FindByToken(Guid token, CancellationToken ct);

    Task<IReadOnlyList<CrawlJob>> ListRecent(int limit, CancellationToken ct);

    Task<Result<CrawlJob>> FindReusable(PageKey key, DateTimeOffset freshSince, DateTimeOffset failureFreshSince, CancellationToken ct);

    Task<int> Insert(CrawlJob job, CancellationToken ct);

    Task<Result<int>> InsertKeyed(CrawlJob job, PageKey key, int maxActivePerOwner, CancellationToken ct);

    Task Save(CrawlJob job, CancellationToken ct);

    Task<IReadOnlyList<int>> CompleteFinishedJobs(DateTimeOffset now, CancellationToken ct);
}
