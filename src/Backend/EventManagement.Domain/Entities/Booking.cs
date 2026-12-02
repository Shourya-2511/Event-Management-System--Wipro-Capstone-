using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Exceptions;

namespace EventManagement.Domain.Entities;

/// <summary>
/// A participant's registration for an event. There is at most ONE booking row per
/// (EventId, UserId) - enforced by a unique index - so a participant who cancels and
/// books again re-activates the same row instead of creating a duplicate.
/// </summary>
public class Booking : BaseEntity
{
    // Required by EF Core
    private Booking()
    {
    }

    public Guid EventId { get; private set; }
    public Event? Event { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public BookingStatus Status { get; private set; }
    public DateTime BookedAt { get; private set; }
    public DateTime? ConfirmedAt { get; private set; }
    public DateTime? WaitlistedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public bool Attended { get; private set; }

    public bool IsActive => Status is BookingStatus.Confirmed or BookingStatus.Waitlisted;

    public static Booking CreateConfirmed(Guid eventId, string userId, DateTime utcNow)
    {
        var booking = New(eventId, userId, utcNow);
        booking.Status = BookingStatus.Confirmed;
        booking.ConfirmedAt = utcNow;
        return booking;
    }

    public static Booking CreateWaitlisted(Guid eventId, string userId, DateTime utcNow)
    {
        var booking = New(eventId, userId, utcNow);
        booking.Status = BookingStatus.Waitlisted;
        booking.WaitlistedAt = utcNow;
        return booking;
    }

    /// <summary>Re-activates a previously cancelled booking.</summary>
    public void Rebook(bool seatAvailable, DateTime utcNow)
    {
        if (IsActive)
        {
            throw new DomainException("This booking is already active.");
        }

        BookedAt = utcNow;
        CancelledAt = null;
        Attended = false;

        if (seatAvailable)
        {
            Status = BookingStatus.Confirmed;
            ConfirmedAt = utcNow;
            WaitlistedAt = null;
        }
        else
        {
            Status = BookingStatus.Waitlisted;
            WaitlistedAt = utcNow;
            ConfirmedAt = null;
        }

        Touch(utcNow);
    }

    public void Cancel(DateTime utcNow)
    {
        if (Status == BookingStatus.Cancelled)
        {
            throw new DomainException("The booking is already cancelled.");
        }

        Status = BookingStatus.Cancelled;
        CancelledAt = utcNow;
        Attended = false;
        Touch(utcNow);
    }

    public void PromoteFromWaitlist(DateTime utcNow)
    {
        if (Status != BookingStatus.Waitlisted)
        {
            throw new DomainException("Only waitlisted bookings can be promoted.");
        }

        Status = BookingStatus.Confirmed;
        ConfirmedAt = utcNow;
        Touch(utcNow);
    }

    public void MarkAttendance(bool attended, DateTime utcNow)
    {
        if (Status != BookingStatus.Confirmed)
        {
            throw new DomainException("Attendance can only be recorded for confirmed bookings.");
        }

        Attended = attended;
        Touch(utcNow);
    }

    private static Booking New(Guid eventId, string userId, DateTime utcNow)
    {
        if (eventId == Guid.Empty)
        {
            throw new DomainException("EventId is required.");
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new DomainException("UserId is required.");
        }

        return new Booking
        {
            EventId = eventId,
            UserId = userId,
            BookedAt = utcNow,
            CreatedAt = utcNow
        };
    }
}
