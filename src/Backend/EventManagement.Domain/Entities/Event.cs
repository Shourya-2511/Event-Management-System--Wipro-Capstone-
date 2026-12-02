using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Exceptions;

namespace EventManagement.Domain.Entities;

/// <summary>
/// Event aggregate. Owns its seat counter (<see cref="ConfirmedCount"/>) and a
/// <see cref="ConcurrencyStamp"/> that EF Core uses as an optimistic concurrency token,
/// so two simultaneous bookings can never both take the last seat.
/// </summary>
public class Event : BaseEntity
{
    public const int MaxCapacity = 100_000;

    // Required by EF Core
    private Event()
    {
    }

    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public EventCategory Category { get; private set; }
    public DateTime StartDate { get; private set; }
    public DateTime EndDate { get; private set; }
    public string Location { get; private set; } = string.Empty;
    public int Capacity { get; private set; }
    public int ConfirmedCount { get; private set; }
    public EventStatus Status { get; private set; } = EventStatus.Draft;
    public string OrganiserId { get; private set; } = string.Empty;
    public bool ReminderSent { get; private set; }
    public Guid ConcurrencyStamp { get; private set; } = Guid.NewGuid();

    public ICollection<Booking> Bookings { get; private set; } = new List<Booking>();

    public int AvailableSeats => Math.Max(0, Capacity - ConfirmedCount);

    public bool IsFull => ConfirmedCount >= Capacity;

    public static Event Create(
        string title,
        string description,
        EventCategory category,
        DateTime startDate,
        DateTime endDate,
        string location,
        int capacity,
        string organiserId,
        DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(organiserId))
        {
            throw new DomainException("An event must have an organiser.");
        }

        var ev = new Event
        {
            OrganiserId = organiserId,
            Status = EventStatus.Draft,
            CreatedAt = utcNow
        };
        ev.ApplyDetails(title, description, category, startDate, endDate, location, capacity, utcNow);
        return ev;
    }

    public void Update(
        string title,
        string description,
        EventCategory category,
        DateTime startDate,
        DateTime endDate,
        string location,
        int capacity,
        DateTime utcNow)
    {
        if (Status is EventStatus.Cancelled or EventStatus.Completed)
        {
            throw new DomainException($"A {Status.ToString().ToLowerInvariant()} event cannot be edited.");
        }

        if (capacity < ConfirmedCount)
        {
            throw new DomainException(
                $"Capacity cannot be reduced below the number of confirmed bookings ({ConfirmedCount}).");
        }

        ApplyDetails(title, description, category, startDate, endDate, location, capacity, utcNow);
        Touch(utcNow);
        NewStamp();
    }

    public void Publish(DateTime utcNow)
    {
        if (Status != EventStatus.Draft)
        {
            throw new DomainException("Only draft events can be published.");
        }

        if (StartDate <= utcNow)
        {
            throw new DomainException("An event that has already started cannot be published.");
        }

        Status = EventStatus.Published;
        Touch(utcNow);
        NewStamp();
    }

    public void Cancel(DateTime utcNow)
    {
        if (Status == EventStatus.Completed)
        {
            throw new DomainException("A completed event cannot be cancelled.");
        }

        if (Status == EventStatus.Cancelled)
        {
            throw new DomainException("The event is already cancelled.");
        }

        Status = EventStatus.Cancelled;
        ConfirmedCount = 0;
        Touch(utcNow);
        NewStamp();
    }

    public void Complete(DateTime utcNow)
    {
        if (Status != EventStatus.Published)
        {
            throw new DomainException("Only published events can be marked as completed.");
        }

        Status = EventStatus.Completed;
        Touch(utcNow);
        NewStamp();
    }

    /// <summary>True when participants may currently book this event.</summary>
    public bool IsOpenForBooking(DateTime utcNow) => Status == EventStatus.Published && StartDate > utcNow;

    /// <summary>
    /// Attempts to take one seat. Returns false (without throwing) when the event is full,
    /// so the caller can place the participant on the waitlist instead.
    /// </summary>
    public bool TryReserveSeat()
    {
        if (IsFull)
        {
            return false;
        }

        ConfirmedCount++;
        NewStamp();
        return true;
    }

    public void ReleaseSeat()
    {
        if (ConfirmedCount > 0)
        {
            ConfirmedCount--;
        }

        NewStamp();
    }

    public void MarkReminderSent(DateTime utcNow)
    {
        ReminderSent = true;
        Touch(utcNow);
        NewStamp();
    }

    private void ApplyDetails(
        string title,
        string description,
        EventCategory category,
        DateTime startDate,
        DateTime endDate,
        string location,
        int capacity,
        DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Title is required.");
        }

        if (string.IsNullOrWhiteSpace(location))
        {
            throw new DomainException("Location is required.");
        }

        if (capacity <= 0 || capacity > MaxCapacity)
        {
            throw new DomainException($"Capacity must be between 1 and {MaxCapacity}.");
        }

        var normalizedStart = startDate.Kind == DateTimeKind.Local
            ? startDate.ToUniversalTime()
            : DateTime.SpecifyKind(startDate, DateTimeKind.Utc);
        var normalizedEnd = endDate.Kind == DateTimeKind.Local
            ? endDate.ToUniversalTime()
            : DateTime.SpecifyKind(endDate, DateTimeKind.Utc);

        if (normalizedEnd < normalizedStart)
        {
            throw new DomainException("End date must be on or after the start date.");
        }

        if (Status == EventStatus.Draft && normalizedStart <= utcNow)
        {
            throw new DomainException("Event start date must be in the future.");
        }

        if (Status == EventStatus.Published && normalizedStart != StartDate && normalizedStart <= utcNow)
        {
            throw new DomainException("Published event start date cannot be moved into the past.");
        }

        Title = title.Trim();
        Description = description?.Trim() ?? string.Empty;
        Category = category;
        StartDate = normalizedStart;
        EndDate = normalizedEnd;
        Location = location.Trim();
        Capacity = capacity;
    }

    private void NewStamp() => ConcurrencyStamp = Guid.NewGuid();
}
