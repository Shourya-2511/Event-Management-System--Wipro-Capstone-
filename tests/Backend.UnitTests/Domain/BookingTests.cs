using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Exceptions;
using static Backend.UnitTests.TestSupport.TestData;

namespace Backend.UnitTests.Domain;

public class BookingTests
{
    private static readonly Guid EventId = Guid.NewGuid();

    [Fact]
    public void CreateConfirmed_SetsConfirmedState()
    {
        var b = Booking.CreateConfirmed(EventId, ParticipantId, Now);

        Assert.Equal(BookingStatus.Confirmed, b.Status);
        Assert.Equal(Now, b.ConfirmedAt);
        Assert.True(b.IsActive);
    }

    [Fact]
    public void CreateWaitlisted_SetsWaitlistTimestamp()
    {
        var b = Booking.CreateWaitlisted(EventId, ParticipantId, Now);

        Assert.Equal(BookingStatus.Waitlisted, b.Status);
        Assert.Equal(Now, b.WaitlistedAt);
        Assert.Null(b.ConfirmedAt);
    }

    [Fact]
    public void Cancel_Twice_Throws()
    {
        var b = Booking.CreateConfirmed(EventId, ParticipantId, Now);
        b.Cancel(Now);

        Assert.False(b.IsActive);
        Assert.Throws<DomainException>(() => b.Cancel(Now));
    }

    [Fact]
    public void PromoteFromWaitlist_OnlyForWaitlisted()
    {
        var confirmed = Booking.CreateConfirmed(EventId, ParticipantId, Now);
        Assert.Throws<DomainException>(() => confirmed.PromoteFromWaitlist(Now));

        var waitlisted = Booking.CreateWaitlisted(EventId, OtherParticipantId, Now);
        waitlisted.PromoteFromWaitlist(Now.AddHours(1));
        Assert.Equal(BookingStatus.Confirmed, waitlisted.Status);
        Assert.Equal(Now.AddHours(1), waitlisted.ConfirmedAt);
    }

    [Fact]
    public void Rebook_ActiveBooking_Throws()
    {
        var b = Booking.CreateConfirmed(EventId, ParticipantId, Now);
        Assert.Throws<DomainException>(() => b.Rebook(true, Now));
    }

    [Theory]
    [InlineData(true, BookingStatus.Confirmed)]
    [InlineData(false, BookingStatus.Waitlisted)]
    public void Rebook_CancelledBooking_Reactivates(bool seatAvailable, BookingStatus expected)
    {
        var b = Booking.CreateConfirmed(EventId, ParticipantId, Now);
        b.Cancel(Now);

        b.Rebook(seatAvailable, Now.AddMinutes(5));

        Assert.Equal(expected, b.Status);
        Assert.Null(b.CancelledAt);
    }

    [Fact]
    public void MarkAttendance_RequiresConfirmedBooking()
    {
        var waitlisted = Booking.CreateWaitlisted(EventId, ParticipantId, Now);
        Assert.Throws<DomainException>(() => waitlisted.MarkAttendance(true, Now));

        var confirmed = Booking.CreateConfirmed(EventId, OtherParticipantId, Now);
        confirmed.MarkAttendance(true, Now);
        Assert.True(confirmed.Attended);
    }
}
