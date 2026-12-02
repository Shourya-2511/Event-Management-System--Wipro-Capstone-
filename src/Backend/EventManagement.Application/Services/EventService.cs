using EventManagement.Application.Common;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.Common.Models;
using EventManagement.Application.DTOs;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace EventManagement.Application.Services;

public interface IEventService
{
    /// <summary>Public catalogue: published, upcoming events only.</summary>
    Task<PagedResult<EventDto>> BrowseAsync(EventQuery query, CancellationToken ct = default);

    /// <summary>Organiser: own events. SuperAdmin: all events. Any status.</summary>
    Task<PagedResult<EventDto>> GetManagedAsync(EventQuery query, CancellationToken ct = default);

    Task<EventDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<EventDto> CreateAsync(CreateEventRequest request, CancellationToken ct = default);
    Task<EventDto> UpdateAsync(Guid id, UpdateEventRequest request, CancellationToken ct = default);
    Task<EventDto> PublishAsync(Guid id, CancellationToken ct = default);
    Task<EventDto> CancelAsync(Guid id, CancellationToken ct = default);
    Task<EventDto> CompleteAsync(Guid id, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public sealed class EventService : IEventService
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IWaitlistPromoter _promoter;
    private readonly INotificationService _notifications;
    private readonly ILogger<EventService> _logger;

    public EventService(
        IUnitOfWork uow,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IWaitlistPromoter promoter,
        INotificationService notifications,
        ILogger<EventService> logger)
    {
        _uow = uow;
        _currentUser = currentUser;
        _clock = clock;
        _promoter = promoter;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<PagedResult<EventDto>> BrowseAsync(EventQuery query, CancellationToken ct = default)
    {
        var criteria = new EventSearchCriteria(
            query.Search,
            query.Category,
            query.From ?? _clock.UtcNow,
            query.To,
            EventStatus.Published,
            OrganiserId: null,
            Math.Max(1, query.Page),
            Math.Clamp(query.PageSize, 1, 100));

        return Map(await _uow.Events.SearchAsync(criteria, ct));
    }

    public async Task<PagedResult<EventDto>> GetManagedAsync(EventQuery query, CancellationToken ct = default)
    {
        var userId = _currentUser.RequireUserId();
        _currentUser.EnsureOrganiserOrAdmin();

        var criteria = new EventSearchCriteria(
            query.Search,
            query.Category,
            query.From,
            query.To,
            query.Status,
            _currentUser.IsAdmin() ? null : userId,
            Math.Max(1, query.Page),
            Math.Clamp(query.PageSize, 1, 100));

        return Map(await _uow.Events.SearchAsync(criteria, ct));
    }

    public async Task<EventDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var ev = await LoadAsync(id, ct);

        // Drafts are private to their organiser and SuperAdmin.
        if (ev.Status == EventStatus.Draft && !_currentUser.CanManage(ev))
        {
            throw new NotFoundException("Event", id);
        }

        return EventDto.From(ev);
    }

    public async Task<EventDto> CreateAsync(CreateEventRequest request, CancellationToken ct = default)
    {
        var userId = _currentUser.RequireUserId();
        _currentUser.EnsureOrganiserOrAdmin();
        var now = _clock.UtcNow;

        var ev = Event.Create(
            request.Title,
            request.Description,
            request.Category,
            request.StartDate,
            request.EndDate,
            request.Location,
            request.Capacity,
            userId,
            now);

        if (request.PublishNow)
        {
            ev.Publish(now);
        }

        await _uow.Events.AddAsync(ev, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Event {EventId} '{Title}' created by {UserId}", ev.Id, ev.Title, userId);
        return EventDto.From(ev);
    }

    public async Task<EventDto> UpdateAsync(Guid id, UpdateEventRequest request, CancellationToken ct = default)
    {
        var (dto, promoted) = await ConcurrencyRetry.ExecuteAsync(() =>
            _uow.ExecuteInTransactionAsync(async token =>
            {
                var ev = await LoadAsync(id, token);
                _currentUser.EnsureCanManage(ev);

                ev.Update(
                    request.Title,
                    request.Description,
                    request.Category,
                    request.StartDate,
                    request.EndDate,
                    request.Location,
                    request.Capacity,
                    _clock.UtcNow);
                _uow.Events.Update(ev);

                // A capacity increase frees seats -> fill them from the waitlist.
                var promotedBookings = await _promoter.PromoteAsync(ev, token);

                await _uow.SaveChangesAsync(token);
                return (EventDto.From(ev), promotedBookings);
            }, ct));

        await NotifyPromotedAsync(promoted, dto.Title, ct);
        return dto;
    }

    public async Task<EventDto> PublishAsync(Guid id, CancellationToken ct = default)
    {
        var ev = await LoadAsync(id, ct);
        _currentUser.EnsureCanManage(ev);

        ev.Publish(_clock.UtcNow);
        _uow.Events.Update(ev);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Event {EventId} published", ev.Id);
        return EventDto.From(ev);
    }

    public async Task<EventDto> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var (dto, affected) = await ConcurrencyRetry.ExecuteAsync(() =>
            _uow.ExecuteInTransactionAsync(async token =>
            {
                var ev = await LoadAsync(id, token);
                _currentUser.EnsureCanManage(ev);

                var now = _clock.UtcNow;
                ev.Cancel(now);
                _uow.Events.Update(ev);

                var activeBookings = await _uow.Bookings.GetActiveByEventAsync(ev.Id, token);
                foreach (var booking in activeBookings)
                {
                    booking.Cancel(now);
                    _uow.Bookings.Update(booking);
                }

                await _uow.SaveChangesAsync(token);
                return (EventDto.From(ev), activeBookings.Select(b => b.UserId).ToList());
            }, ct));

        foreach (var userId in affected)
        {
            await _notifications.SendAsync(
                userId,
                NotificationType.EventCancelled,
                $"Event cancelled: {dto.Title}",
                $"We're sorry - '{dto.Title}' scheduled for {dto.StartDate:dd MMM yyyy HH:mm} UTC has been cancelled. Your booking has been cancelled automatically.",
                dto.Id,
                ct);
        }

        _logger.LogInformation("Event {EventId} cancelled; {Count} bookings cancelled", dto.Id, affected.Count);
        return dto;
    }

    public async Task<EventDto> CompleteAsync(Guid id, CancellationToken ct = default)
    {
        var ev = await LoadAsync(id, ct);
        _currentUser.EnsureCanManage(ev);

        ev.Complete(_clock.UtcNow);
        _uow.Events.Update(ev);
        await _uow.SaveChangesAsync(ct);
        return EventDto.From(ev);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var ev = await LoadAsync(id, ct);
        _currentUser.EnsureCanManage(ev);

        if (await _uow.Bookings.AnyActiveAsync(ev.Id, ct))
        {
            throw new ConflictException("This event has active bookings. Cancel the event instead of deleting it.");
        }

        _uow.Events.Remove(ev);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Event {EventId} deleted", id);
    }

    private async Task<Event> LoadAsync(Guid id, CancellationToken ct) =>
        await _uow.Events.GetByIdAsync(id, ct) ?? throw new NotFoundException("Event", id);

    private async Task NotifyPromotedAsync(IReadOnlyList<Booking> promoted, string title, CancellationToken ct)
    {
        foreach (var booking in promoted)
        {
            await _notifications.SendAsync(
                booking.UserId,
                NotificationType.PromotedFromWaitlist,
                $"You're in! Seat confirmed for {title}",
                $"A seat opened up and your waitlisted booking for '{title}' is now confirmed.",
                booking.EventId,
                ct);
        }
    }

    private static PagedResult<EventDto> Map(PagedResult<Event> page) =>
        new(page.Items.Select(EventDto.From).ToList(), page.TotalCount, page.Page, page.PageSize);
}
