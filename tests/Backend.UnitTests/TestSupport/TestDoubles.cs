using EventManagement.Application.Common.Interfaces;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;

namespace Backend.UnitTests.TestSupport;

internal static class TestData
{
    public static readonly DateTime Now = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    public const string AdminId = "admin-1";
    public const string OrganiserId = "organiser-1";
    public const string OtherOrganiserId = "organiser-2";
    public const string ParticipantId = "participant-1";
    public const string OtherParticipantId = "participant-2";

    public static Event DraftEvent(int capacity = 10, string organiserId = OrganiserId) =>
        Event.Create(
            "Clean Architecture Workshop",
            "Hands-on session",
            EventCategory.Workshop,
            Now.AddDays(10),
            Now.AddDays(10).AddHours(4),
            "Pune",
            capacity,
            organiserId,
            Now);

    public static Event PublishedEvent(int capacity = 10, int confirmed = 0, string organiserId = OrganiserId)
    {
        var ev = DraftEvent(capacity, organiserId);
        ev.Publish(Now);
        for (var i = 0; i < confirmed; i++)
        {
            ev.TryReserveSeat();
        }

        return ev;
    }
}

internal sealed class FakeClock : IDateTimeProvider
{
    public DateTime UtcNow { get; set; } = TestData.Now;
}

internal sealed class FakeCurrentUser : ICurrentUserService
{
    public FakeCurrentUser(string? userId, string? role)
    {
        UserId = userId;
        Role = role;
    }

    public string? UserId { get; }
    public string? Role { get; }
    public bool IsAuthenticated => UserId is not null;
    public bool IsInRole(string role) => Role == role;

    public static FakeCurrentUser Participant(string id = TestData.ParticipantId) => new(id, Roles.Participant);
    public static FakeCurrentUser Organiser(string id = TestData.OrganiserId) => new(id, Roles.EventOrganiser);
    public static FakeCurrentUser Admin() => new(TestData.AdminId, Roles.SuperAdmin);
    public static FakeCurrentUser Anonymous() => new(null, null);
}

/// <summary>
/// Unit of work over mocked repositories. Transactions simply invoke the action;
/// <see cref="SaveFailures"/> lets a test simulate concurrency conflicts.
/// </summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public FakeUnitOfWork(IEventRepository events, IBookingRepository bookings)
    {
        Events = events;
        Bookings = bookings;
    }

    public IEventRepository Events { get; }
    public IBookingRepository Bookings { get; }

    public int SaveChangesCalls { get; private set; }
    public int TransactionCalls { get; private set; }
    public Queue<Exception> SaveFailures { get; } = new();

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        SaveChangesCalls++;
        if (SaveFailures.Count > 0)
        {
            throw SaveFailures.Dequeue();
        }

        return Task.FromResult(1);
    }

    public Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        TransactionCalls++;
        return action(ct);
    }
}
