using Backend.UnitTests.TestSupport;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.Services;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using static Backend.UnitTests.TestSupport.TestData;

namespace Backend.UnitTests.Application;

public class BookingServiceTests
{
    private readonly Mock<IEventRepository> _events = new();
    private readonly Mock<IBookingRepository> _bookings = new();
    private readonly Mock<INotificationService> _notifications = new();
    private readonly FakeClock _clock = new();
    private readonly FakeUnitOfWork _uow;

    public BookingServiceTests()
    {
        _uow = new FakeUnitOfWork(_events.Object, _bookings.Object);

        _bookings.Setup(b => b.GetWaitlistAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Booking>());
        _bookings.Setup(b => b.GetWaitlistPositionAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private BookingService CreateSut(ICurrentUserService? user = null) =>
        new(
            _uow,
            user ?? FakeCurrentUser.Participant(),
            _clock,
            new WaitlistPromoter(_uow, _clock),
            _notifications.Object,
            NullLogger<BookingService>.Instance);

    private void GivenEvent(Event ev) =>
        _events.Setup(e => e.GetByIdAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ev);

    // ------------------------------------------------------------------ booking

    [Fact]
    public async Task Book_WhenSeatsAvailable_ConfirmsAndTakesSeat()
    {
        var ev = PublishedEvent(capacity: 10, confirmed: 3);
        GivenEvent(ev);

        var result = await CreateSut().BookAsync(ev.Id);

        Assert.Equal(BookingStatus.Confirmed, result.Status);
        Assert.Null(result.WaitlistPosition);
        Assert.Equal(4, ev.ConfirmedCount);
        _bookings.Verify(b => b.AddAsync(
            It.Is<Booking>(x => x.UserId == ParticipantId && x.Status == BookingStatus.Confirmed),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(1, _uow.TransactionCalls);
        _notifications.Verify(n => n.SendAsync(
            ParticipantId, NotificationType.BookingConfirmed, It.IsAny<string>(), It.IsAny<string>(),
            ev.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Book_WhenEventIsFull_JoinsWaitlistWithoutOverbooking()
    {
        var ev = PublishedEvent(capacity: 2, confirmed: 2);
        GivenEvent(ev);
        _bookings.Setup(b => b.GetWaitlistPositionAsync(ev.Id, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);

        var result = await CreateSut().BookAsync(ev.Id);

        Assert.Equal(BookingStatus.Waitlisted, result.Status);
        Assert.Equal(3, result.WaitlistPosition);
        Assert.Equal(2, ev.ConfirmedCount); // capacity never exceeded
        _notifications.Verify(n => n.SendAsync(
            ParticipantId, NotificationType.BookingWaitlisted, It.IsAny<string>(), It.IsAny<string>(),
            ev.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Book_WhenAlreadyConfirmed_ThrowsConflict_AndDoesNotTakeSeat()
    {
        var ev = PublishedEvent(capacity: 10, confirmed: 1);
        GivenEvent(ev);
        var existing = Booking.CreateConfirmed(ev.Id, ParticipantId, Now);
        _bookings.Setup(b => b.GetByEventAndUserAsync(ev.Id, ParticipantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => CreateSut().BookAsync(ev.Id));

        Assert.Contains("already booked", ex.Message);
        Assert.Equal(1, ev.ConfirmedCount);
        Assert.Equal(0, _uow.SaveChangesCalls);
    }

    [Fact]
    public async Task Book_WhenAlreadyWaitlisted_ThrowsConflict()
    {
        var ev = PublishedEvent(capacity: 1, confirmed: 1);
        GivenEvent(ev);
        _bookings.Setup(b => b.GetByEventAndUserAsync(ev.Id, ParticipantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Booking.CreateWaitlisted(ev.Id, ParticipantId, Now));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => CreateSut().BookAsync(ev.Id));
        Assert.Contains("waitlist", ex.Message);
    }

    [Fact]
    public async Task Book_AfterCancellingEarlier_ReactivatesSameBookingRow()
    {
        var ev = PublishedEvent(capacity: 5);
        GivenEvent(ev);
        var previous = Booking.CreateConfirmed(ev.Id, ParticipantId, Now.AddDays(-1));
        previous.Cancel(Now.AddHours(-1));
        _bookings.Setup(b => b.GetByEventAndUserAsync(ev.Id, ParticipantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(previous);

        var result = await CreateSut().BookAsync(ev.Id);

        Assert.Equal(previous.Id, result.Id);
        Assert.Equal(BookingStatus.Confirmed, previous.Status);
        _bookings.Verify(b => b.AddAsync(It.IsAny<Booking>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Book_DraftEvent_ThrowsConflict()
    {
        var ev = DraftEvent();
        GivenEvent(ev);

        await Assert.ThrowsAsync<ConflictException>(() => CreateSut().BookAsync(ev.Id));
    }

    [Fact]
    public async Task Book_UnknownEvent_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().BookAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Book_Anonymous_ThrowsAuthenticationFailed()
    {
        await Assert.ThrowsAsync<AuthenticationFailedException>(
            () => CreateSut(FakeCurrentUser.Anonymous()).BookAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Book_RetriesAfterConcurrencyConflict_AndSucceeds()
    {
        // Every attempt re-reads a fresh copy of the event, just like EF after ChangeTracker.Clear().
        var attempts = 0;
        _events.Setup(e => e.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                attempts++;
                return PublishedEvent(capacity: 10, confirmed: 5);
            });
        _uow.SaveFailures.Enqueue(new ConcurrencyConflictException("someone else took a seat"));

        var result = await CreateSut().BookAsync(Guid.NewGuid());

        Assert.Equal(BookingStatus.Confirmed, result.Status);
        Assert.Equal(2, attempts);
        Assert.Equal(2, _uow.SaveChangesCalls);
    }

    [Fact]
    public async Task Book_PersistentConcurrencyConflict_GivesUpAfterMaxAttempts()
    {
        _events.Setup(e => e.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => PublishedEvent());
        for (var i = 0; i < 5; i++)
        {
            _uow.SaveFailures.Enqueue(new ConcurrencyConflictException("conflict"));
        }

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => CreateSut().BookAsync(Guid.NewGuid()));
        Assert.Equal(3, _uow.SaveChangesCalls);
    }

    // ------------------------------------------------------------------ cancellation + waitlist promotion

    [Fact]
    public async Task Cancel_ConfirmedBooking_PromotesFirstWaitlistedParticipant()
    {
        var ev = PublishedEvent(capacity: 2, confirmed: 2);
        GivenEvent(ev);

        var cancelling = Booking.CreateConfirmed(ev.Id, ParticipantId, Now.AddMinutes(-30));
        var firstInLine = Booking.CreateWaitlisted(ev.Id, "waiter-1", Now.AddMinutes(-20));
        _bookings.Setup(b => b.GetByIdAsync(cancelling.Id, It.IsAny<CancellationToken>())).ReturnsAsync(cancelling);
        _bookings.Setup(b => b.GetWaitlistAsync(ev.Id, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { firstInLine });

        var result = await CreateSut().CancelAsync(cancelling.Id);

        Assert.Equal(BookingStatus.Cancelled, result.Status);
        Assert.Equal(BookingStatus.Confirmed, firstInLine.Status);
        Assert.Equal(2, ev.ConfirmedCount); // seat released then immediately re-filled
        _notifications.Verify(n => n.SendAsync(
            "waiter-1", NotificationType.PromotedFromWaitlist, It.IsAny<string>(), It.IsAny<string>(),
            ev.Id, It.IsAny<CancellationToken>()), Times.Once);
        _notifications.Verify(n => n.SendAsync(
            ParticipantId, NotificationType.BookingCancelled, It.IsAny<string>(), It.IsAny<string>(),
            ev.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Cancel_ConfirmedBooking_WithEmptyWaitlist_FreesSeat()
    {
        var ev = PublishedEvent(capacity: 5, confirmed: 3);
        GivenEvent(ev);
        var booking = Booking.CreateConfirmed(ev.Id, ParticipantId, Now);
        _bookings.Setup(b => b.GetByIdAsync(booking.Id, It.IsAny<CancellationToken>())).ReturnsAsync(booking);

        await CreateSut().CancelAsync(booking.Id);

        Assert.Equal(2, ev.ConfirmedCount);
    }

    [Fact]
    public async Task Cancel_WaitlistedBooking_DoesNotReleaseSeatOrPromote()
    {
        var ev = PublishedEvent(capacity: 1, confirmed: 1);
        GivenEvent(ev);
        var waitlisted = Booking.CreateWaitlisted(ev.Id, ParticipantId, Now);
        _bookings.Setup(b => b.GetByIdAsync(waitlisted.Id, It.IsAny<CancellationToken>())).ReturnsAsync(waitlisted);

        await CreateSut().CancelAsync(waitlisted.Id);

        Assert.Equal(1, ev.ConfirmedCount);
        _bookings.Verify(b => b.GetWaitlistAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Cancel_SomeoneElsesBooking_ThrowsForbidden()
    {
        var ev = PublishedEvent(confirmed: 1);
        GivenEvent(ev);
        var booking = Booking.CreateConfirmed(ev.Id, OtherParticipantId, Now);
        _bookings.Setup(b => b.GetByIdAsync(booking.Id, It.IsAny<CancellationToken>())).ReturnsAsync(booking);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => CreateSut().CancelAsync(booking.Id));
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
    }

    [Fact]
    public async Task Cancel_ByOrganiserOfTheEvent_IsAllowed()
    {
        var ev = PublishedEvent(confirmed: 1, organiserId: OrganiserId);
        GivenEvent(ev);
        var booking = Booking.CreateConfirmed(ev.Id, ParticipantId, Now);
        _bookings.Setup(b => b.GetByIdAsync(booking.Id, It.IsAny<CancellationToken>())).ReturnsAsync(booking);

        await CreateSut(FakeCurrentUser.Organiser()).CancelAsync(booking.Id);

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
    }

    [Fact]
    public async Task Cancel_ByDifferentOrganiser_ThrowsForbidden()
    {
        var ev = PublishedEvent(confirmed: 1, organiserId: OrganiserId);
        GivenEvent(ev);
        var booking = Booking.CreateConfirmed(ev.Id, ParticipantId, Now);
        _bookings.Setup(b => b.GetByIdAsync(booking.Id, It.IsAny<CancellationToken>())).ReturnsAsync(booking);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => CreateSut(FakeCurrentUser.Organiser(OtherOrganiserId)).CancelAsync(booking.Id));
    }

    [Fact]
    public async Task Cancel_AlreadyCancelled_ThrowsConflict()
    {
        var ev = PublishedEvent();
        GivenEvent(ev);
        var booking = Booking.CreateConfirmed(ev.Id, ParticipantId, Now);
        booking.Cancel(Now);
        _bookings.Setup(b => b.GetByIdAsync(booking.Id, It.IsAny<CancellationToken>())).ReturnsAsync(booking);

        await Assert.ThrowsAsync<ConflictException>(() => CreateSut().CancelAsync(booking.Id));
    }

    [Fact]
    public async Task Cancel_AfterEventStarted_ThrowsConflict()
    {
        var ev = PublishedEvent(confirmed: 1);
        GivenEvent(ev);
        var booking = Booking.CreateConfirmed(ev.Id, ParticipantId, Now);
        _bookings.Setup(b => b.GetByIdAsync(booking.Id, It.IsAny<CancellationToken>())).ReturnsAsync(booking);
        _clock.UtcNow = ev.StartDate.AddMinutes(5);

        await Assert.ThrowsAsync<ConflictException>(() => CreateSut().CancelAsync(booking.Id));
    }

    // ------------------------------------------------------------------ attendance

    [Fact]
    public async Task MarkAttendance_BookingOfAnotherEvent_ThrowsNotFound()
    {
        var ev = PublishedEvent(confirmed: 1);
        GivenEvent(ev);
        var foreign = Booking.CreateConfirmed(Guid.NewGuid(), ParticipantId, Now);
        _bookings.Setup(b => b.GetByIdAsync(foreign.Id, It.IsAny<CancellationToken>())).ReturnsAsync(foreign);

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateSut(FakeCurrentUser.Organiser()).MarkAttendanceAsync(ev.Id, foreign.Id, true));
    }

    [Fact]
    public async Task MarkAttendance_ConfirmedBooking_ByOrganiser_SetsFlag()
    {
        var ev = PublishedEvent(confirmed: 1);
        GivenEvent(ev);
        var booking = Booking.CreateConfirmed(ev.Id, ParticipantId, Now);
        _bookings.Setup(b => b.GetByIdAsync(booking.Id, It.IsAny<CancellationToken>())).ReturnsAsync(booking);

        await CreateSut(FakeCurrentUser.Organiser()).MarkAttendanceAsync(ev.Id, booking.Id, true);

        Assert.True(booking.Attended);
        Assert.Equal(1, _uow.SaveChangesCalls);
    }
}
