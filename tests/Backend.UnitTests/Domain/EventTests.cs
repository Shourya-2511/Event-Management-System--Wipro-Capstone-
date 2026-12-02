using Backend.UnitTests.TestSupport;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Domain.Exceptions;
using static Backend.UnitTests.TestSupport.TestData;

namespace Backend.UnitTests.Domain;

public class EventTests
{
    [Fact]
    public void Create_StartsAsDraft_WithNoSeatsTaken()
    {
        var ev = DraftEvent(capacity: 25);

        Assert.Equal(EventStatus.Draft, ev.Status);
        Assert.Equal(0, ev.ConfirmedCount);
        Assert.Equal(25, ev.AvailableSeats);
        Assert.Equal(OrganiserId, ev.OrganiserId);
    }

    [Fact]
    public void Create_InThePast_Throws()
    {
        Assert.Throws<DomainException>(() => Event.Create(
            "Old", "", EventCategory.Webinar, Now.AddDays(-1), Now, "Online", 10, OrganiserId, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Create_WithInvalidCapacity_Throws(int capacity)
    {
        Assert.Throws<DomainException>(() => DraftEvent(capacity));
    }

    [Fact]
    public void Create_EndBeforeStart_Throws()
    {
        Assert.Throws<DomainException>(() => Event.Create(
            "Bad dates", "", EventCategory.Webinar, Now.AddDays(5), Now.AddDays(4), "Online", 10, OrganiserId, Now));
    }

    [Fact]
    public void Publish_Draft_BecomesPublished()
    {
        var ev = DraftEvent();
        ev.Publish(Now);
        Assert.Equal(EventStatus.Published, ev.Status);
        Assert.True(ev.IsOpenForBooking(Now));
    }

    [Fact]
    public void Publish_Twice_Throws()
    {
        var ev = PublishedEvent();
        Assert.Throws<DomainException>(() => ev.Publish(Now));
    }

    [Fact]
    public void Publish_AfterStartDate_Throws()
    {
        var ev = DraftEvent();
        Assert.Throws<DomainException>(() => ev.Publish(Now.AddDays(11)));
    }

    [Fact]
    public void TryReserveSeat_StopsAtCapacity()
    {
        var ev = PublishedEvent(capacity: 2);

        Assert.True(ev.TryReserveSeat());
        Assert.True(ev.TryReserveSeat());
        Assert.False(ev.TryReserveSeat());

        Assert.Equal(2, ev.ConfirmedCount);
        Assert.True(ev.IsFull);
        Assert.Equal(0, ev.AvailableSeats);
    }

    [Fact]
    public void TryReserveSeat_ChangesConcurrencyStamp()
    {
        var ev = PublishedEvent();
        var before = ev.ConcurrencyStamp;

        ev.TryReserveSeat();

        Assert.NotEqual(before, ev.ConcurrencyStamp);
    }

    [Fact]
    public void ReleaseSeat_NeverGoesNegative()
    {
        var ev = PublishedEvent();
        ev.ReleaseSeat();
        Assert.Equal(0, ev.ConfirmedCount);
    }

    [Fact]
    public void Update_CapacityBelowConfirmed_Throws()
    {
        var ev = PublishedEvent(capacity: 10, confirmed: 6);

        Assert.Throws<DomainException>(() => ev.Update(
            ev.Title, ev.Description, ev.Category, ev.StartDate, ev.EndDate, ev.Location, 5, Now));
    }

    [Fact]
    public void Update_CancelledEvent_Throws()
    {
        var ev = PublishedEvent();
        ev.Cancel(Now);

        Assert.Throws<DomainException>(() => ev.Update(
            "New", "", EventCategory.Other, ev.StartDate, ev.EndDate, "X", 10, Now));
    }

    [Fact]
    public void Cancel_ResetsSeatsAndClosesBooking()
    {
        var ev = PublishedEvent(confirmed: 3);

        ev.Cancel(Now);

        Assert.Equal(EventStatus.Cancelled, ev.Status);
        Assert.Equal(0, ev.ConfirmedCount);
        Assert.False(ev.IsOpenForBooking(Now));
    }

    [Fact]
    public void Complete_OnlyFromPublished()
    {
        var draft = DraftEvent();
        Assert.Throws<DomainException>(() => draft.Complete(Now));

        var published = PublishedEvent();
        published.Complete(Now);
        Assert.Equal(EventStatus.Completed, published.Status);
        Assert.Throws<DomainException>(() => published.Cancel(Now));
    }

    [Fact]
    public void Update_PublishedEventMovingStartDateIntoPast_Throws()
    {
        var ev = PublishedEvent();

        Assert.Throws<DomainException>(() => ev.Update(
            ev.Title, ev.Description, ev.Category, Now.AddMinutes(-10), ev.EndDate, ev.Location, ev.Capacity, Now));
    }

    [Fact]
    public void Update_PublishedEventAlreadyStarted_AllowsUpdatingLocationAndCapacity()
    {
        var ev = PublishedEvent(capacity: 10);
        var duringEvent = ev.StartDate.AddMinutes(15);

        ev.Update(ev.Title, "Updated room", ev.Category, ev.StartDate, ev.EndDate, "Hall B", 15, duringEvent);

        Assert.Equal("Hall B", ev.Location);
        Assert.Equal(15, ev.Capacity);
    }
}
