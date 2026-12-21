namespace Ostra.Crawler.Core.Crawling;

public sealed class ChromeCircuit(TimeProvider timeProvider)
{
    public const int FailureThreshold = 3;
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan TrialWait = TimeSpan.FromSeconds(1);

    private readonly Lock _gate = new();
    private int _failures;
    private DateTimeOffset? _openedAt;
    private bool _trialInFlight;

    public bool TryEnter(out TimeSpan retryAfter)
    {
        lock (_gate)
        {
            retryAfter = TimeSpan.Zero;
            if (_openedAt is null)
            {
                return true;
            }

            var remaining = Cooldown - (timeProvider.GetUtcNow() - _openedAt.Value);
            if (remaining > TimeSpan.Zero)
            {
                retryAfter = remaining;
                return false;
            }

            if (_trialInFlight)
            {
                retryAfter = TrialWait;
                return false;
            }

            _trialInFlight = true;
            return true;
        }
    }

    public void RecordSuccess()
    {
        lock (_gate)
        {
            _failures = 0;
            _openedAt = null;
            _trialInFlight = false;
        }
    }

    public void RecordFailure()
    {
        lock (_gate)
        {
            _trialInFlight = false;
            _failures++;
            if (_failures >= FailureThreshold || _openedAt is not null)
            {
                _openedAt = timeProvider.GetUtcNow();
            }
        }
    }

    public void AbandonTrial()
    {
        lock (_gate)
        {
            _trialInFlight = false;
        }
    }

    public bool TryGetOpenWait(out TimeSpan retryAfter)
    {
        lock (_gate)
        {
            retryAfter = TimeSpan.Zero;
            if (_openedAt is null)
            {
                return false;
            }

            var remaining = Cooldown - (timeProvider.GetUtcNow() - _openedAt.Value);
            if (remaining > TimeSpan.Zero)
            {
                retryAfter = remaining;
                return true;
            }

            if (_trialInFlight)
            {
                retryAfter = TrialWait;
                return true;
            }

            return false;
        }
    }
}
