using System.ComponentModel.DataAnnotations;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.DTOs;

public class EventRequestBase : IValidatableObject
{
    [Required, StringLength(200, MinimumLength = 3)]
    public string Title { get; init; } = string.Empty;

    [StringLength(4000)]
    public string Description { get; init; } = string.Empty;

    [Required]
    public EventCategory Category { get; init; }

    [Required]
    public DateTime StartDate { get; init; }

    [Required]
    public DateTime EndDate { get; init; }

    [Required, StringLength(300, MinimumLength = 2)]
    public string Location { get; init; } = string.Empty;

    [Range(1, Event.MaxCapacity)]
    public int Capacity { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndDate < StartDate)
        {
            yield return new ValidationResult("End date must be on or after the start date.", new[] { nameof(EndDate) });
        }
    }
}

public sealed class CreateEventRequest : EventRequestBase
{
    /// <summary>When true the event is published immediately after creation.</summary>
    public bool PublishNow { get; init; }
}

public sealed class UpdateEventRequest : EventRequestBase
{
}

public sealed class EventQuery
{
    public string? Search { get; init; }
    public EventCategory? Category { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public EventStatus? Status { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 12;
}

public sealed record EventDto(
    Guid Id,
    string Title,
    string Description,
    EventCategory Category,
    DateTime StartDate,
    DateTime EndDate,
    string Location,
    int Capacity,
    int ConfirmedCount,
    int AvailableSeats,
    EventStatus Status,
    string OrganiserId,
    DateTime CreatedAt)
{
    public static EventDto From(Event e) => new(
        e.Id,
        e.Title,
        e.Description,
        e.Category,
        e.StartDate,
        e.EndDate,
        e.Location,
        e.Capacity,
        e.ConfirmedCount,
        e.AvailableSeats,
        e.Status,
        e.OrganiserId,
        e.CreatedAt);
}
