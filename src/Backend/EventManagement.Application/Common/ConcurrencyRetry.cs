using EventManagement.Application.Common.Exceptions;

namespace EventManagement.Application.Common;

/// <summary>
/// Re-runs an operation when the database reports an optimistic-concurrency conflict.
/// Each attempt re-reads fresh data, so e.g. a booking that lost the race for the last
/// seat is retried and correctly lands on the waitlist.
/// </summary>
public static class ConcurrencyRetry
{
    public const int DefaultMaxAttempts = 3;

    public static async Task<T> ExecuteAsync<T>(Func<Task<T>> operation, int maxAttempts = DefaultMaxAttempts)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (ConcurrencyConflictException) when (attempt < maxAttempts)
            {
                // Small jittered back-off so competing requests do not collide again.
                await Task.Delay(Random.Shared.Next(10, 50) * attempt);
            }
        }
    }
}
