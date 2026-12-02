using EventManagement.Application.Common;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.Common.Models;
using EventManagement.Application.DTOs;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Services;

public interface IReportService
{
    /// <summary>Organiser: own events. SuperAdmin: all events.</summary>
    Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default);

    Task<AttendanceReportDto> GetAttendanceReportAsync(Guid eventId, CancellationToken ct = default);

    /// <summary>SuperAdmin only: dashboard + user statistics.</summary>
    Task<SystemReportDto> GetSystemReportAsync(CancellationToken ct = default);
}

public sealed class ReportService : IReportService
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserService _users;
    private readonly IDateTimeProvider _clock;

    public ReportService(IUnitOfWork uow, ICurrentUserService currentUser, IUserService users, IDateTimeProvider clock)
    {
        _uow = uow;
        _currentUser = currentUser;
        _users = users;
        _clock = clock;
    }

    public async Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var userId = _currentUser.RequireUserId();
        _currentUser.EnsureOrganiserOrAdmin();

        var organiserId = _currentUser.IsAdmin() ? null : userId;
        return await BuildDashboardAsync(organiserId, ct);
    }

    public async Task<AttendanceReportDto> GetAttendanceReportAsync(Guid eventId, CancellationToken ct = default)
    {
        var ev = await _uow.Events.GetByIdAsync(eventId, ct) ?? throw new NotFoundException("Event", eventId);
        _currentUser.EnsureCanManage(ev);

        var bookings = await _uow.Bookings.GetByEventAsync(eventId, ct);
        var users = await _users.GetSummariesAsync(bookings.Select(b => b.UserId).Distinct(), ct);

        // Waitlist positions are derived from the FIFO order of WaitlistedAt (Id breaks ties).
        var waitlistOrder = bookings
            .Where(b => b.Status == BookingStatus.Waitlisted)
            .OrderBy(b => b.WaitlistedAt)
            .ThenBy(b => b.Id)
            .Select((b, index) => (b.Id, Position: index + 1))
            .ToDictionary(x => x.Id, x => x.Position);

        var attendees = bookings
            .OrderBy(b => b.Status)
            .ThenBy(b => b.BookedAt)
            .Select(b =>
            {
                users.TryGetValue(b.UserId, out var u);
                return new AttendeeDto(
                    b.Id,
                    b.UserId,
                    u?.FullName ?? "(deleted user)",
                    u?.Email ?? string.Empty,
                    b.Status,
                    b.BookedAt,
                    waitlistOrder.TryGetValue(b.Id, out var pos) ? (int?)pos : null,
                    b.Attended);
            })
            .ToList();

        var confirmed = bookings.Count(b => b.Status == BookingStatus.Confirmed);
        var waitlisted = bookings.Count(b => b.Status == BookingStatus.Waitlisted);
        var attended = bookings.Count(b => b.Status == BookingStatus.Confirmed && b.Attended);

        return new AttendanceReportDto(
            ev.Id,
            ev.Title,
            ev.StartDate,
            ev.Location,
            ev.Status,
            ev.Capacity,
            confirmed,
            waitlisted,
            attended,
            Percent(attended, confirmed),
            attendees);
    }

    public async Task<SystemReportDto> GetSystemReportAsync(CancellationToken ct = default)
    {
        _currentUser.RequireUserId();
        if (!_currentUser.IsAdmin())
        {
            throw new ForbiddenAccessException("Only the SuperAdmin can view system reports.");
        }

        var dashboard = await BuildDashboardAsync(null, ct);
        var roleCounts = await _users.GetRoleCountsAsync(ct);
        return new SystemReportDto(dashboard, roleCounts, roleCounts.Values.Sum());
    }

    internal async Task<DashboardDto> BuildDashboardAsync(string? organiserId, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var events = await _uow.Events.GetForReportAsync(organiserId, ct);
        var counts = events.Count == 0
            ? new Dictionary<Guid, EventBookingCounts>()
            : (await _uow.Bookings.GetCountsAsync(organiserId, ct)).ToDictionary(c => c.EventId);

        var stats = events
            .OrderByDescending(e => e.StartDate)
            .Select(e => ToStats(e, counts.TryGetValue(e.Id, out var c) ? c : null))
            .ToList();

        // Utilisation ignores cancelled events (their seats are no longer on offer).
        var active = stats.Where(s => s.Status != EventStatus.Cancelled).ToList();
        var totalCapacity = active.Sum(s => s.Capacity);
        var totalConfirmed = active.Sum(s => s.Confirmed);

        return new DashboardDto(
            TotalEvents: events.Count,
            DraftEvents: events.Count(e => e.Status == EventStatus.Draft),
            PublishedEvents: events.Count(e => e.Status == EventStatus.Published),
            CancelledEvents: events.Count(e => e.Status == EventStatus.Cancelled),
            CompletedEvents: events.Count(e => e.Status == EventStatus.Completed),
            UpcomingEvents: events.Count(e => e.Status == EventStatus.Published && e.StartDate > now),
            TotalCapacity: totalCapacity,
            TotalRegistrations: totalConfirmed,
            TotalWaitlisted: stats.Sum(s => s.Waitlisted),
            TotalCancellations: stats.Sum(s => s.Cancelled),
            TotalAttended: stats.Sum(s => s.Attended),
            CapacityUtilisationPercent: Percent(totalConfirmed, totalCapacity),
            Events: stats);
    }

    private static EventStatsDto ToStats(Event e, EventBookingCounts? c)
    {
        var confirmed = c?.Confirmed ?? 0;
        return new EventStatsDto(
            e.Id,
            e.Title,
            e.Category,
            e.Status,
            e.StartDate,
            e.Capacity,
            confirmed,
            c?.Waitlisted ?? 0,
            c?.Cancelled ?? 0,
            c?.Attended ?? 0,
            Percent(confirmed, e.Capacity));
    }

    internal static double Percent(int part, int whole) =>
        whole <= 0 ? 0 : Math.Round(part * 100.0 / whole, 2);
}
