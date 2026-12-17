using FluentResults;
using Ostra.Crawler.Core.Common;
using Ostra.Crawler.Core.Domain;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Tests.Fakes;

public sealed class FakeRobotsStore : IRobotsStore
{
    private readonly Dictionary<string, RobotsRules> _rows = [];

    public int GetCalls { get; private set; }
    public int SaveCalls { get; private set; }

    public void Seed(RobotsRules rules) => _rows[rules.Host] = rules;

    public Task<Result<RobotsRules>> Find(string host, CancellationToken ct)
    {
        GetCalls++;
        return Task.FromResult(_rows.TryGetValue(host, out var rules) ? Result.Ok(rules) : Result.Fail<RobotsRules>(new NotFoundError("missing")));
    }

    public Task Save(RobotsRules rules, CancellationToken ct)
    {
        SaveCalls++;
        _rows[rules.Host] = rules;
        return Task.CompletedTask;
    }
}
