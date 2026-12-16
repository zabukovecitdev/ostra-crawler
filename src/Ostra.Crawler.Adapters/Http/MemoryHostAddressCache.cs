using FluentResults;
using Ostra.Crawler.Core.Common;
using System.Collections.Concurrent;
using Ostra.Crawler.Core.Ports;

namespace Ostra.Crawler.Adapters.Http;

public sealed class MemoryHostAddressCache(IHostAddressCache inner) : IHostAddressCache
{
    public const int MaxEntries = 10_000;

    private readonly ConcurrentDictionary<string, Result<ResolvedHost>> _entries = new(StringComparer.OrdinalIgnoreCase);

    public async Task<Result<ResolvedHost>> Find(string host, CancellationToken ct)
    {
        if (_entries.TryGetValue(host, out var known))
        {
            return known;
        }

        var found = await inner.Find(host, ct);
        Remember(host, found);
        return found;
    }

    public async Task Save(ResolvedHost resolved, CancellationToken ct)
    {
        Remember(resolved.Host, Result.Ok(resolved));
        await inner.Save(resolved, ct);
    }

    public async Task Clear(string host, CancellationToken ct)
    {
        Remember(host, Result.Fail<ResolvedHost>(new NotFoundError($"No addresses are cached for {host}.")));
        await inner.Clear(host, ct);
    }

    private void Remember(string host, Result<ResolvedHost> value)
    {
        if (_entries.Count >= MaxEntries)
        {
            _entries.Clear();
        }

        _entries[host] = value;
    }
}
