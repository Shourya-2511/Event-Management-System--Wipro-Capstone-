using Backend.UnitTests.TestSupport;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.DTOs;
using EventManagement.Application.Services;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using static Backend.UnitTests.TestSupport.TestData;

namespace Backend.UnitTests.Application;

public class EventServiceTests
{
    private readonly Mock<IEventRepository> _events = new();
    private readonly Mock<IBookingRepository> _bookings = new();
    private readonly Mock<INotificationService> _notifications = new();
    private readonly FakeClock _clock = new();
    private readonly FakeUnitOfWork _uow;

    public EventServiceTests()
    {
        _uow = new FakeUnitOfWork(_events.Object, _bookings.Object);
        _bookings.Setup(b => b.GetWaitlistAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Booking>());
        _bookings.Setup(b => b.GetActiveByEventAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Booking>());
    }

    private EventService CreateSut(ICurrentUserService user) =>
        new(_uow, user, _clock, new WaitlistPromoter(_uow, _clock), _notifications.Object, NullLogger<EventService>.Instance);

    private void GivenEvent(Event ev) =>
        _events.Setup(e => e.GetByIdAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ev);

    private static UpdateEventRequest UpdateFrom(Event ev, int capacity) => new()
    {
        Title = ev.Title,
        Description = ev.Description,
        Category = ev.Category,
        StartDate = ev.StartDate,
        EndDate = ev.EndDate,
        Location = ev.Location,
        Capacity = capacity
    };

    private static CreateEventRequest NewEventRequest(bool publishNow = false) => new()
    {
        Title = "Azure Bootcamp",
        Description = "App Service + Azure SQL",
        Category = EventCategory.Training,
        StartDate = Now.AddDays(3),
        EndDate = Now.AddDays(3).AddHours(5),
        Location = "Online",
        Capacity = 40,
        PublishNow = publishNow
    };

    [Fact]
    public async Task Create_AsOrganiser_CreatesDraftOwnedByCaller()
    {
        Event? saved = null;
        _events.Setup(e => e.AddAsync(It.IsAny<Event>(), It.IsAny<CancellationToken>()))
            .Callback<Event, CancellationToken>((e, _) => saved = e)
            .Returns(Task.CompletedTask);

        var dto = await CreateSut(FakeCurrentUser.Organiser()).CreateAsync(NewEventRequest());

        Assert.NotNull(saved);
        Assert.Equal(OrganiserId, saved!.OrganiserId);
        Assert.Equal(EventStatus.Draft, dto.Status);
        Assert.Equal(40, dto.AvailableSeats);
        Assert.Equal(1, _uow.SaveChangesCalls);
    }

    [Fact]
    public async Task Create_WithPublishNow_PublishesImmediately()
    {
        var dto = await CreateSut(FakeCurrentUser.Organiser()).CreateAsync(NewEventRequest(publishNow: true));
        Assert.Equal(EventStatus.Published, dto.Status);
    }

    [Fact]
    public async Task Create_AsParticipant_ThrowsForbidden()
    {
        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => CreateSut(FakeCurrentUser.Participant()).CreateAsync(NewEventRequest()));
    }

    [Fact]
    public async Task Update_ByAnotherOrganiser_ThrowsForbidden()
    {
        var ev = PublishedEvent(organiserId: OrganiserId);
        GivenEvent(ev);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => CreateSut(FakeCurrentUser.Organiser(OtherOrganiserId)).UpdateAsync(ev.Id, UpdateFrom(ev, 20)));
    }

    [Fact]
    public async Task Update_BySuperAdmin_IsAllowedOnAnyEvent()
    {
        var ev = PublishedEvent(capacity: 10, organiserId: OtherOrganiserId);
        GivenEvent(ev);

        var dto = await CreateSut(FakeCurrentUser.Admin()).UpdateAsync(ev.Id, UpdateFrom(ev, 15));

        Assert.Equal(15, dto.Capacity);
    }

    [Fact]
    public async Task Update_IncreasingCapacity_PromotesWaitlistedParticipants()
    {
        var ev = PublishedEvent(capacity: 2, confirmed: 2);
        GivenEvent(ev);
        var w1 = Booking.CreateWaitlisted(ev.Id, "w1", Now.AddMinutes(1));
        var w2 = Booking.CreateWaitlisted(ev.Id, "w2", Now.AddMinutes(2));
        _bookings.Setup(b => b.GetWaitlistAsync(ev.Id, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { w1, w2 });

        var dto = await CreateSut(FakeCurrentUser.Organiser()).UpdateAsync(ev.Id, UpdateFrom(ev, 4));

        Assert.Equal(4, dto.ConfirmedCount);
        Assert.Equal(BookingStatus.Confirmed, w1.Status);
        Assert.Equal(BookingStatus.Confirmed, w2.Status);
        _notifications.Verify(n => n.SendAsync(
            It.IsAny<string>(), NotificationType.PromotedFromWaitlist, It.IsAny<string>(), It.IsAny<string>(),
            ev.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Update_CapacityBelowConfirmedSeats_ThrowsDomainException()
    {
        var ev = PublishedEvent(capacity: 10, confirmed: 8);
        GivenEvent(ev);

        await Assert.ThrowsAsync<DomainException>(
            () => CreateSut(FakeCurrentUser.Organiser()).UpdateAsync(ev.Id, UpdateFrom(ev, 5)));
    }

    [Fact]
    public async Task Cancel_CancelsEveryActiveBooking_AndNotifiesParticipants()
    {
        var ev = PublishedEvent(capacity: 2, confirmed: 2);
        GivenEvent(ev);
        var active = new[]
        {
            Booking.CreateConfirmed(ev.Id, "p1", Now),
            Booking.CreateConfirmed(ev.Id, "p2", Now),
            Booking.CreateWaitlisted(ev.Id, "p3", Now)
        };
        _bookings.Setup(b => b.GetActiveByEventAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(active);

        var dto = await CreateSut(FakeCurrentUser.Organiser()).CancelAsync(ev.Id);

        Assert.Equal(EventStatus.Cancelled, dto.Status);
        Assert.All(active, b => Assert.Equal(BookingStatus.Cancelled, b.Status));
        _notifications.Verify(n => n.SendAsync(
            It.IsAny<string>(), NotificationType.EventCancelled, It.IsAny<string>(), It.IsAny<string>(),
            ev.Id, It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact]
    public async Task Delete_WithActiveBookings_ThrowsConflict()
    {
        var ev = PublishedEvent(confirmed: 1);
        GivenEvent(ev);
        _bookings.Setup(b => b.AnyActiveAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => CreateSut(FakeCurrentUser.Organiser()).DeleteAsync(ev.Id));
        _events.Verify(e => e.Remove(It.IsAny<Event>()), Times.Never);
    }

    [Fact]
    public async Task Delete_DraftWithoutBookings_RemovesEvent()
    {
        var ev = DraftEvent();
        GivenEvent(ev);

        await CreateSut(FakeCurrentUser.Organiser()).DeleteAsync(ev.Id);

        _events.Verify(e => e.Remove(ev), Times.Once);
    }

    [Fact]
    public async Task GetById_DraftEvent_IsHiddenFromParticipants()
    {
        var ev = DraftEvent();
        GivenEvent(ev);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut(FakeCurrentUser.Participant()).GetByIdAsync(ev.Id));
    }

    [Fact]
    public async Task GetManaged_AsOrganiser_FiltersByOwnId_AsAdmin_SeesAll()
    {
        EventSearchCriteria? captured = null;
        _events.Setup(e => e.SearchAsync(It.IsAny<EventSearchCriteria>(), It.IsAny<CancellationToken>()))
            .Callback<EventSearchCriteria, CancellationToken>((c, _) => captured = c)
            .ReturnsAsync(new EventManagement.Application.Common.Models.PagedResult<Event>(Array.Empty<Event>(), 0, 1, 12));

        await CreateSut(FakeCurrentUser.Organiser()).GetManagedAsync(new EventQuery());
        Assert.Equal(OrganiserId, captured!.OrganiserId);

        await CreateSut(FakeCurrentUser.Admin()).GetManagedAsync(new EventQuery());
        Assert.Null(captured!.OrganiserId);
    }

    [Fact]
    public async Task Browse_OnlyReturnsPublishedUpcomingEvents()
    {
        EventSearchCriteria? captured = null;
        _events.Setup(e => e.SearchAsync(It.IsAny<EventSearchCriteria>(), It.IsAny<CancellationToken>()))
            .Callback<EventSearchCriteria, CancellationToken>((c, _) => captured = c)
            .ReturnsAsync(new EventManagement.Application.Common.Models.PagedResult<Event>(Array.Empty<Event>(), 0, 1, 12));

        await CreateSut(FakeCurrentUser.Anonymous()).BrowseAsync(new EventQuery { Status = EventStatus.Draft });

        Assert.Equal(EventStatus.Published, captured!.Status);
        Assert.Equal<DateTime?>(Now, captured.From);
    }
}
