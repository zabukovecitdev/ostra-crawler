using FluentResults;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Jobs;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakeCrawlJobRepository : ICrawlJobRepository
{
    private readonly Dictionary<int, CrawlJob> _jobs = [];
    private int _nextId = 42;

    public List<CrawlJob> Saved { get; } = [];
    public IReadOnlyList<int> FinishedJobIds { get; set; } = [];

    public void Add(CrawlJob job) => _jobs[job.Id] = job;

    public Task<Result<CrawlJob>> Find(int id, CancellationToken ct) =>
        Task.FromResult(_jobs.TryGetValue(id, out var job) ? Result.Ok(job) : Result.Fail<CrawlJob>(new JobNotFoundError(id)));

    public Task<Result<CrawlJob>> FindByToken(Guid token, CancellationToken ct)
    {
        var job = _jobs.Values.FirstOrDefault(candidate => candidate.Token == token);
        return Task.FromResult(job is null ? Result.Fail<CrawlJob>(new NotFoundError("missing")) : Result.Ok(job));
    }

    public Task<IReadOnlyList<CrawlJob>> ListRecent(int limit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CrawlJob>>(_jobs.Values.Take(limit).ToList());

    public Task<int> Insert(CrawlJob job, CancellationToken ct)
    {
        var id = _nextId++;
        _jobs[id] = job;
        return Task.FromResult(id);
    }

    public Dictionary<string, CrawlJob> Keyed { get; } = [];

    public Task<Result<CrawlJob>> FindActiveByKey(CrawlKey key, CancellationToken ct) =>
        Task.FromResult(Keyed.TryGetValue(key.Hash, out var job) && job.Status is not (CrawlJobStatus.Failed or CrawlJobStatus.Cancelled)
            ? Result.Ok(job)
            : Result.Fail<CrawlJob>(new NotFoundError("missing")));

    public Task<Result<int>> InsertKeyed(CrawlJob job, CrawlKey key, int maxActivePerOwner, CancellationToken ct)
    {
        var active = Keyed.Values.Count(other => other.OwnerUserId == job.OwnerUserId && other.Status is CrawlJobStatus.Pending or CrawlJobStatus.Running);
        if (job.OwnerUserId is not null && active >= maxActivePerOwner)
        {
            return Task.FromResult(Result.Fail<int>(new TooManyRequestsError("Cap reached.", 60)));
        }

        var id = _nextId++;
        _jobs[id] = job;
        Keyed[key.Hash] = job;
        return Task.FromResult(Result.Ok(id));
    }

    public Task Save(CrawlJob job, CancellationToken ct)
    {
        Saved.Add(job);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<int>> CompleteFinishedJobs(DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(FinishedJobIds);
}
