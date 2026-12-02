using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs;

public sealed record EventStatsDto(
    Guid EventId,
    string Title,
    EventCategory Category,
    EventStatus Status,
    DateTime StartDate,
    int Capacity,
    int Confirmed,
    int Waitlisted,
    int Cancelled,
    int Attended,
    double UtilisationPercent);

public sealed record DashboardDto(
    int TotalEvents,
    int DraftEvents,
    int PublishedEvents,
    int CancelledEvents,
    int CompletedEvents,
    int UpcomingEvents,
    int TotalCapacity,
    int TotalRegistrations,
    int TotalWaitlisted,
    int TotalCancellations,
    int TotalAttended,
    double CapacityUtilisationPercent,
    IReadOnlyList<EventStatsDto> Events);

public sealed record AttendeeDto(
    Guid BookingId,
    string UserId,
    string FullName,
    string Email,
    BookingStatus Status,
    DateTime BookedAt,
    int? WaitlistPosition,
    bool Attended);

public sealed record AttendanceReportDto(
    Guid EventId,
    string EventTitle,
    DateTime StartDate,
    string Location,
    EventStatus Status,
    int Capacity,
    int Confirmed,
    int Waitlisted,
    int Attended,
    double AttendanceRatePercent,
    IReadOnlyList<AttendeeDto> Attendees);

public sealed record SystemReportDto(
    DashboardDto Dashboard,
    IReadOnlyDictionary<string, int> UsersByRole,
    int TotalUsers);

public sealed record AdminUserDto(
    string Id,
    string Email,
    string FullName,
    string Role,
    bool IsActive,
    DateTime CreatedAt);

public sealed record UserSummaryDto(string Id, string FullName, string Email);

public sealed class ChangeRoleRequest
{
    [Required]
    public string Role { get; init; } = string.Empty;
}

public sealed class SetUserStatusRequest
{
    public bool IsActive { get; init; }
}
