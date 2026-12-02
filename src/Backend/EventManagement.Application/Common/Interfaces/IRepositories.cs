using EventManagement.Application.Common.Models;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Common.Interfaces;

/// <summary>Generic repository for simple aggregate persistence.</summary>
public interface IRepository<T> where T : class
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}

public interface IEventRepository : IRepository<Event>
{
    /// <summary>Paged search. A null OrganiserId in the criteria means any organiser.</summary>
    Task<PagedResult<Event>> SearchAsync(
        EventSearchCriteria criteria,
        CancellationToken ct = default);

    /// <summary>All events (optionally for one organiser), untracked, for reporting.</summary>
    Task<IReadOnlyList<Event>> GetForReportAsync(string? organiserId, CancellationToken ct = default);

    /// <summary>Published events starting before <paramref name="untilUtc"/> that have not had reminders sent.</summary>
    Task<IReadOnlyList<Event>> GetDueForReminderAsync(DateTime nowUtc, DateTime untilUtc, CancellationToken ct = default);

    /// <summary>Published events whose end date has passed.</summary>
    Task<IReadOnlyList<Event>> GetFinishedPublishedAsync(DateTime nowUtc, CancellationToken ct = default);
}

public interface IBookingRepository : IRepository<Booking>
{
    Task<Booking?> GetByEventAndUserAsync(Guid eventId, string userId, CancellationToken ct = default);

    /// <summary>A user's bookings, with the Event navigation loaded.</summary>
    Task<IReadOnlyList<Booking>> GetByUserAsync(string userId, CancellationToken ct = default);

    Task<IReadOnlyList<Booking>> GetByEventAsync(Guid eventId, CancellationToken ct = default);

    Task<IReadOnlyList<Booking>> GetActiveByEventAsync(Guid eventId, CancellationToken ct = default);

    /// <summary>Oldest-first waitlist for an event (FIFO promotion order).</summary>
    Task<IReadOnlyList<Booking>> GetWaitlistAsync(Guid eventId, int take, CancellationToken ct = default);

    /// <summary>1-based position of a waitlisted booking.</summary>
    Task<int> GetWaitlistPositionAsync(Guid eventId, DateTime waitlistedAt, CancellationToken ct = default);

    /// <summary>Booking counts per event (optionally only for one organiser's events).</summary>
    Task<IReadOnlyList<EventBookingCounts>> GetCountsAsync(string? organiserId, CancellationToken ct = default);

    Task<bool> AnyActiveAsync(Guid eventId, CancellationToken ct = default);
}

public sealed record EventSearchCriteria(
    string? Search,
    EventCategory? Category,
    DateTime? From,
    DateTime? To,
    EventStatus? Status,
    string? OrganiserId,
    int Page,
    int PageSize);
