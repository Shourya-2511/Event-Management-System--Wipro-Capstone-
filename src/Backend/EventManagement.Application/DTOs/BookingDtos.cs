using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs;

public sealed class CreateBookingRequest
{
    [Required]
    public Guid EventId { get; init; }
}

public sealed class MarkAttendanceRequest
{
    public bool Attended { get; init; }
}

public sealed record BookingDto(
    Guid Id,
    Guid EventId,
    string EventTitle,
    DateTime EventStartDate,
    string EventLocation,
    EventStatus EventStatus,
    BookingStatus Status,
    DateTime BookedAt,
    DateTime? ConfirmedAt,
    DateTime? CancelledAt,
    int? WaitlistPosition,
    bool Attended)
{
    public static BookingDto From(Booking b, Event e, int? waitlistPosition = null) => new(
        b.Id,
        e.Id,
        e.Title,
        e.StartDate,
        e.Location,
        e.Status,
        b.Status,
        b.BookedAt,
        b.ConfirmedAt,
        b.CancelledAt,
        b.Status == BookingStatus.Waitlisted ? waitlistPosition : null,
        b.Attended);
}

public sealed record NotificationDto(
    Guid Id,
    NotificationType Type,
    string Subject,
    string Message,
    Guid? EventId,
    bool IsRead,
    DateTime CreatedAt);
