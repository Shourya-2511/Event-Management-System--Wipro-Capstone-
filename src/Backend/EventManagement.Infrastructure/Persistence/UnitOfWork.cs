using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _db;
    private readonly ILogger<UnitOfWork> _logger;
    private IEventRepository? _events;
    private IBookingRepository? _bookings;

    public UnitOfWork(AppDbContext db, ILogger<UnitOfWork> logger)
    {
        _db = db;
        _logger = logger;
    }

    public IEventRepository Events => _events ??= new EventRepository(_db);

    public IBookingRepository Bookings => _bookings ??= new BookingRepository(_db);

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            return await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning("Optimistic concurrency conflict: {Message}", ex.Message);
            _db.ChangeTracker.Clear();
            throw new ConcurrencyConflictException(
                "The data was changed by another request. Please try again.", ex);
        }
        catch (DbUpdateException ex)
        {
            // Most commonly the unique (EventId, UserId) index firing for a simultaneous duplicate booking.
            _logger.LogWarning(ex, "Database update failed");
            _db.ChangeTracker.Clear();
            throw new ConcurrencyConflictException(
                "The request conflicted with another change. Please try again.", ex);
        }
    }

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        // The execution strategy is required when SQL Server retry-on-failure is enabled
        // (Azure SQL transient faults) and is a no-op wrapper for SQLite.
        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            try
            {
                var result = await action(ct);
                await transaction.CommitAsync(ct);
                return result;
            }
            catch
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogWarning(rollbackEx, "Transaction rollback failed");
                }

                _db.ChangeTracker.Clear();
                throw;
            }
        });
    }
}
