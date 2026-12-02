using EventManagement.Application.Common;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.DTOs;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace EventManagement.Application.Services;

public interface IBookingService
{
    Task<BookingDto> BookAsync(Guid eventId, CancellationToken ct = default);
    Task<BookingDto> CancelAsync(Guid bookingId, CancellationToken ct = default);
    Task<IReadOnlyList<BookingDto>> GetMyBookingsAsync(CancellationToken ct = default);
    Task MarkAttendanceAsync(Guid eventId, Guid bookingId, bool attended, CancellationToken ct = default);
}

/// <summary>
/// Booking workflow. Business rules enforced here:
/// <list type="bullet">
/// <item>One active booking per participant per event (duplicate prevention + DB unique index).</item>
/// <item>Seats are taken atomically: transaction + optimistic concurrency token on Event + retry.</item>
/// <item>Full event => participant joins the waitlist (FIFO).</item>
/// <item>Cancelling a confirmed booking automatically promotes the next waitlisted participant.</item>
/// </list>
/// </summary>
public sealed class BookingService : IBookingService
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IWaitlistPromoter _promoter;
    private readonly INotificationService _notifications;
    private readonly ILogger<BookingService> _logger;

    public BookingService(
        IUnitOfWork uow,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IWaitlistPromoter promoter,
        INotificationService notifications,
        ILogger<BookingService> logger)
    {
        _uow = uow;
        _currentUser = currentUser;
        _clock = clock;
        _promoter = promoter;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<BookingDto> BookAsync(Guid eventId, CancellationToken ct = default)
    {
        var userId = _currentUser.RequireUserId();

        var dto = await ConcurrencyRetry.ExecuteAsync(() =>
            _uow.ExecuteInTransactionAsync(async token =>
            {
                var now = _clock.UtcNow;
                var ev = await _uow.Events.GetByIdAsync(eventId, token)
                         ?? throw new NotFoundException("Event", eventId);

                if (!ev.IsOpenForBooking(now))
                {
                    throw new ConflictException("This event is not open for booking.");
                }

                var existing = await _uow.Bookings.GetByEventAndUserAsync(eventId, userId, token);
                if (existing is { IsActive: true })
                {
                    throw new ConflictException(existing.Status == BookingStatus.Waitlisted
                        ? "You are already on the waitlist for this event."
                        : "You have already booked this event.");
                }

                var seatReserved = ev.TryReserveSeat();
                if (seatReserved)
                {
                    _uow.Events.Update(ev);
                }

                Booking booking;
                if (existing is null)
                {
                    booking = seatReserved
                        ? Booking.CreateConfirmed(ev.Id, userId, now)
                        : Booking.CreateWaitlisted(ev.Id, userId, now);
                    await _uow.Bookings.AddAsync(booking, token);
                }
                else
                {
                    // Previously cancelled booking -> re-activate the same row.
                    existing.Rebook(seatReserved, now);
                    _uow.Bookings.Update(existing);
                    booking = existing;
                }

                await _uow.SaveChangesAsync(token);

                int? position = null;
                if (booking.Status == BookingStatus.Waitlisted && booking.WaitlistedAt is { } waitlistedAt)
                {
                    position = await _uow.Bookings.GetWaitlistPositionAsync(ev.Id, waitlistedAt, token);
                }

                return BookingDto.From(booking, ev, position);
            }, ct));

        if (dto.Status == BookingStatus.Confirmed)
        {
            await _notifications.SendAsync(
                userId,
                NotificationType.BookingConfirmed,
                $"Booking confirmed: {dto.EventTitle}",
                $"Your seat for '{dto.EventTitle}' on {dto.EventStartDate:dd MMM yyyy HH:mm} UTC at {dto.EventLocation} is confirmed.",
                dto.EventId,
                ct);
        }
        else
        {
            await _notifications.SendAsync(
                userId,
                NotificationType.BookingWaitlisted,
                $"Added to waitlist: {dto.EventTitle}",
                $"'{dto.EventTitle}' is full. You are #{dto.WaitlistPosition} on the waitlist and will be confirmed automatically if a seat opens up.",
                dto.EventId,
                ct);
        }

        _logger.LogInformation("User {UserId} booked event {EventId} -> {Status}", userId, eventId, dto.Status);
        return dto;
    }

    public async Task<BookingDto> CancelAsync(Guid bookingId, CancellationToken ct = default)
    {
        _currentUser.RequireUserId();

        var (dto, bookingUserId, promoted) = await ConcurrencyRetry.ExecuteAsync(() =>
            _uow.ExecuteInTransactionAsync(async token =>
            {
                var now = _clock.UtcNow;
                var booking = await _uow.Bookings.GetByIdAsync(bookingId, token)
                              ?? throw new NotFoundException("Booking", bookingId);
                var ev = await _uow.Events.GetByIdAsync(booking.EventId, token)
                         ?? throw new NotFoundException("Event", booking.EventId);

                var isOwner = booking.UserId == _currentUser.UserId;
                if (!isOwner && !_currentUser.CanManage(ev))
                {
                    throw new ForbiddenAccessException("You can only cancel your own bookings.");
                }

                if (!booking.IsActive)
                {
                    throw new ConflictException("This booking is already cancelled.");
                }

                if (ev.Status == EventStatus.Completed || ev.StartDate <= now)
                {
                    throw new ConflictException("Bookings cannot be cancelled once the event has started.");
                }

                var wasConfirmed = booking.Status == BookingStatus.Confirmed;
                booking.Cancel(now);
                _uow.Bookings.Update(booking);

                IReadOnlyList<Booking> promotedBookings = Array.Empty<Booking>();
                if (wasConfirmed)
                {
                    ev.ReleaseSeat();
                    _uow.Events.Update(ev);
                    promotedBookings = await _promoter.PromoteAsync(ev, token);
                }

                await _uow.SaveChangesAsync(token);
                return (BookingDto.From(booking, ev), booking.UserId, promotedBookings);
            }, ct));

        await _notifications.SendAsync(
            bookingUserId,
            NotificationType.BookingCancelled,
            $"Booking cancelled: {dto.EventTitle}",
            $"Your booking for '{dto.EventTitle}' on {dto.EventStartDate:dd MMM yyyy HH:mm} UTC has been cancelled.",
            dto.EventId,
            ct);

        foreach (var p in promoted)
        {
            await _notifications.SendAsync(
                p.UserId,
                NotificationType.PromotedFromWaitlist,
                $"You're in! Seat confirmed for {dto.EventTitle}",
                $"A seat opened up and your waitlisted booking for '{dto.EventTitle}' is now confirmed.",
                dto.EventId,
                ct);
        }

        _logger.LogInformation(
            "Booking {BookingId} cancelled; {PromotedCount} participant(s) promoted from waitlist",
            bookingId,
            promoted.Count);

        return dto;
    }

    public async Task<IReadOnlyList<BookingDto>> GetMyBookingsAsync(CancellationToken ct = default)
    {
        var userId = _currentUser.RequireUserId();
        var bookings = await _uow.Bookings.GetByUserAsync(userId, ct);

        var result = new List<BookingDto>(bookings.Count);
        foreach (var b in bookings)
        {
            if (b.Event is null)
            {
                continue;
            }

            int? position = null;
            if (b.Status == BookingStatus.Waitlisted && b.WaitlistedAt is { } at)
            {
                position = await _uow.Bookings.GetWaitlistPositionAsync(b.EventId, at, ct);
            }

            result.Add(BookingDto.From(b, b.Event, position));
        }

        return result;
    }

    public async Task MarkAttendanceAsync(Guid eventId, Guid bookingId, bool attended, CancellationToken ct = default)
    {
        var ev = await _uow.Events.GetByIdAsync(eventId, ct) ?? throw new NotFoundException("Event", eventId);
        _currentUser.EnsureCanManage(ev);

        var booking = await _uow.Bookings.GetByIdAsync(bookingId, ct);
        if (booking is null || booking.EventId != eventId)
        {
            throw new NotFoundException("Booking", bookingId);
        }

        booking.MarkAttendance(attended, _clock.UtcNow);
        _uow.Bookings.Update(booking);
        await _uow.SaveChangesAsync(ct);
    }
}
