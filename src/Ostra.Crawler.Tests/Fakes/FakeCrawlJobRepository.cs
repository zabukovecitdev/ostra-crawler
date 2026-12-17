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

    public List<KeyValuePair<string, CrawlJob>> Keyed { get; } = [];

    public Dictionary<Guid, DateTimeOffset> PageFetchedAt { get; } = [];

    public HashSet<Guid> TransientFailures { get; } = [];

    public CrawlJob? RaceWinner { get; set; }

    public Task<Result<CrawlJob>> FindReusable(PageKey key, ReuseWindow window, CancellationToken ct)
    {
        var job = Keyed
            .Where(pair => pair.Key == key.Hash)
            .Select(pair => pair.Value)
            .Where(candidate => IsLive(candidate, window.PendingSince) || IsReusable(candidate, window.FreshSince, window.FailureFreshSince))
            .OrderByDescending(candidate => IsLive(candidate, window.PendingSince))
            .ThenByDescending(candidate => PageFetchedAt.TryGetValue(candidate.Token, out var fetchedAt) && fetchedAt >= window.FreshSince)
            .ThenByDescending(candidate => candidate.CompletedAt)
            .FirstOrDefault();
        return Task.FromResult(job is null ? Result.Fail<CrawlJob>(new NotFoundError("missing")) : Result.Ok(job));
    }

    private static bool IsLive(CrawlJob job, DateTimeOffset pendingSince) =>
        job.Status is CrawlJobStatus.Running or CrawlJobStatus.Paused || (job.Status == CrawlJobStatus.Pending && job.CreatedAt >= pendingSince);

    private bool IsReusable(CrawlJob job, DateTimeOffset freshSince, DateTimeOffset failureFreshSince)
    {
        if (job.Status != CrawlJobStatus.Completed)
        {
            return false;
        }

        return PageFetchedAt.TryGetValue(job.Token, out var fetchedAt)
            ? fetchedAt >= freshSince
            : job.CompletedAt >= failureFreshSince && !TransientFailures.Contains(job.Token);
    }

    public Task<Result<int>> InsertKeyed(CrawlJob job, PageKey key, KeyedInsertRules rules, CancellationToken ct)
    {
        if (RaceWinner is { } winner)
        {
            RaceWinner = null;
            Keyed.Add(new KeyValuePair<string, CrawlJob>(key.Hash, winner));
            return Task.FromResult(Result.Fail<int>(new DuplicateCrawlKeyError()));
        }

        var active = Keyed.Select(pair => pair.Value).Count(other => other.OwnerUserId == job.OwnerUserId && other.Status is CrawlJobStatus.Pending or CrawlJobStatus.Running);
        if (job.OwnerUserId is not null && active >= rules.MaxActivePerOwner)
        {
            return Task.FromResult(Result.Fail<int>(new TooManyRequestsError("Cap reached.", 60)));
        }

        var id = _nextId++;
        _jobs[id] = job;
        Keyed.Add(new KeyValuePair<string, CrawlJob>(key.Hash, job));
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
