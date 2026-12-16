using FluentResults;

namespace SamoBot.Core.Common;

public sealed class TooManyRequestsError(string message, int retryAfterSeconds) : Error(message)
{
    public int RetryAfterSeconds { get; } = Math.Max(1, retryAfterSeconds);
}
