using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.Common.Models;
using EventManagement.Domain.Common;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence.Repositories;

public class Repository<T> : IRepository<T> where T : BaseEntity
{
    protected readonly AppDbContext Db;

    public Repository(AppDbContext db) => Db = db;

    public virtual async Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await Db.Set<T>().FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task AddAsync(T entity, CancellationToken ct = default) =>
        await Db.Set<T>().AddAsync(entity, ct);

    public void Update(T entity)
    {
        // Entities loaded through this DbContext are already tracked; only attach detached ones.
        if (Db.Entry(entity).State == EntityState.Detached)
        {
            Db.Set<T>().Update(entity);
        }
    }

    public void Remove(T entity) => Db.Set<T>().Remove(entity);
}

public sealed class EventRepository : Repository<Event>, IEventRepository
{
    public EventRepository(AppDbContext db) : base(db)
    {
    }

    public async Task<PagedResult<Event>> SearchAsync(EventSearchCriteria c, CancellationToken ct = default)
    {
        var query = Db.Events.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(c.Search))
        {
            var term = c.Search.Trim().ToLower();
            query = query.Where(e =>
                e.Title.ToLower().Contains(term) ||
                e.Description.ToLower().Contains(term) ||
                e.Location.ToLower().Contains(term));
        }

        if (c.Category.HasValue)
        {
            query = query.Where(e => e.Category == c.Category.Value);
        }

        if (c.Status.HasValue)
        {
            query = query.Where(e => e.Status == c.Status.Value);
        }

        if (c.From.HasValue)
        {
            query = query.Where(e => e.StartDate >= c.From.Value);
        }

        if (c.To.HasValue)
        {
            query = query.Where(e => e.StartDate <= c.To.Value);
        }

        if (!string.IsNullOrEmpty(c.OrganiserId))
        {
            query = query.Where(e => e.OrganiserId == c.OrganiserId);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(e => e.StartDate)
            .Skip((c.Page - 1) * c.PageSize)
            .Take(c.PageSize)
            .ToListAsync(ct);

        return new PagedResult<Event>(items, total, c.Page, c.PageSize);
    }

    public async Task<IReadOnlyList<Event>> GetForReportAsync(string? organiserId, CancellationToken ct = default)
    {
        var query = Db.Events.AsNoTracking();
        if (!string.IsNullOrEmpty(organiserId))
        {
            query = query.Where(e => e.OrganiserId == organiserId);
        }

        return await query.ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Event>> GetDueForReminderAsync(DateTime nowUtc, DateTime untilUtc, CancellationToken ct = default) =>
        await Db.Events
            .Where(e => e.Status == EventStatus.Published && !e.ReminderSent && e.StartDate > nowUtc && e.StartDate <= untilUtc)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Event>> GetFinishedPublishedAsync(DateTime nowUtc, CancellationToken ct = default) =>
        await Db.Events
            .Where(e => e.Status == EventStatus.Published && e.EndDate < nowUtc)
            .ToListAsync(ct);
}

public sealed class BookingRepository : Repository<Booking>, IBookingRepository
{
    public BookingRepository(AppDbContext db) : base(db)
    {
    }

    public async Task<Booking?> GetByEventAndUserAsync(Guid eventId, string userId, CancellationToken ct = default) =>
        await Db.Bookings.FirstOrDefaultAsync(b => b.EventId == eventId && b.UserId == userId, ct);

    public async Task<IReadOnlyList<Booking>> GetByUserAsync(string userId, CancellationToken ct = default) =>
        await Db.Bookings
            .AsNoTracking()
            .Include(b => b.Event)
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.BookedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> GetByEventAsync(Guid eventId, CancellationToken ct = default) =>
        await Db.Bookings
            .AsNoTracking()
            .Where(b => b.EventId == eventId)
            .OrderBy(b => b.BookedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> GetActiveByEventAsync(Guid eventId, CancellationToken ct = default) =>
        await Db.Bookings
            .Where(b => b.EventId == eventId &&
                        (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Waitlisted))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> GetWaitlistAsync(Guid eventId, int take, CancellationToken ct = default) =>
        await Db.Bookings
            .Where(b => b.EventId == eventId && b.Status == BookingStatus.Waitlisted)
            .OrderBy(b => b.WaitlistedAt)
            .ThenBy(b => b.Id)
            .Take(take)
            .ToListAsync(ct);

    public async Task<int> GetWaitlistPositionAsync(Guid eventId, DateTime waitlistedAt, CancellationToken ct = default) =>
        await Db.Bookings.CountAsync(
            b => b.EventId == eventId && b.Status == BookingStatus.Waitlisted && b.WaitlistedAt <= waitlistedAt,
            ct);

    public async Task<IReadOnlyList<EventBookingCounts>> GetCountsAsync(string? organiserId, CancellationToken ct = default)
    {
        var scope = Db.Bookings.AsNoTracking();
        if (!string.IsNullOrEmpty(organiserId))
        {
            scope = scope.Where(b => b.Event!.OrganiserId == organiserId);
        }

        var byStatus = await scope
            .GroupBy(b => new { b.EventId, b.Status })
            .Select(g => new { g.Key.EventId, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);

        var attended = await scope
            .Where(b => b.Status == BookingStatus.Confirmed && b.Attended)
            .GroupBy(b => b.EventId)
            .Select(g => new { EventId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var attendedLookup = attended.ToDictionary(a => a.EventId, a => a.Count);

        return byStatus
            .GroupBy(x => x.EventId)
            .Select(g => new EventBookingCounts(
                g.Key,
                g.Where(x => x.Status == BookingStatus.Confirmed).Sum(x => x.Count),
                g.Where(x => x.Status == BookingStatus.Waitlisted).Sum(x => x.Count),
                g.Where(x => x.Status == BookingStatus.Cancelled).Sum(x => x.Count),
                attendedLookup.TryGetValue(g.Key, out var a) ? a : 0))
            .ToList();
    }

    public async Task<bool> AnyActiveAsync(Guid eventId, CancellationToken ct = default) =>
        await Db.Bookings.AnyAsync(
            b => b.EventId == eventId &&
                 (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Waitlisted),
            ct);
}
