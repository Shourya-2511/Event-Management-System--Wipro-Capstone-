namespace EventManagement.Application.Common.Interfaces;

/// <summary>
/// Coordinates repositories so that all changes in one business operation are
/// committed atomically.
/// </summary>
public interface IUnitOfWork
{
    IEventRepository Events { get; }

    IBookingRepository Bookings { get; }

    /// <summary>
    /// Persists pending changes. Throws <see cref="Exceptions.ConcurrencyConflictException"/>
    /// when another request modified the same rows first.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    /// Runs <paramref name="action"/> inside a database transaction (and the provider's
    /// execution strategy). Rolled back if the action throws.
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default);
}
