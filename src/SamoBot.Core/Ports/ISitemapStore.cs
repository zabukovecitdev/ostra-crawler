using FluentResults;
using SamoBot.Core.Domain;

namespace SamoBot.Core.Ports;

public interface ISitemapStore
{
    Task EnqueueFinishedHosts(TimeSpan refreshAfter, CancellationToken ct);

    Task Enqueue(string host, CancellationToken ct);

    Task RequestWaitingHosts(TimeSpan maxAge, CancellationToken ct);

    Task<Result<SitemapClaim>> ClaimNext(TimeSpan lease, CancellationToken ct);

    Task Release(SitemapClaim claim, CancellationToken ct);

    Task RetryLater(SitemapClaim claim, TimeSpan delay, CancellationToken ct);

    Task<TimeSpan> ReserveFetchSlot(string host, CancellationToken ct);

    Task<Result> Complete(SitemapClaim claim, SitemapWalkResult result, CancellationToken ct);
}
