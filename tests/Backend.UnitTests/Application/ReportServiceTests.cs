using Backend.UnitTests.TestSupport;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.Common.Models;
using EventManagement.Application.DTOs;
using EventManagement.Application.Services;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Moq;
using static Backend.UnitTests.TestSupport.TestData;

namespace Backend.UnitTests.Application;

public class ReportServiceTests
{
    private readonly Mock<IEventRepository> _events = new();
    private readonly Mock<IBookingRepository> _bookings = new();
    private readonly Mock<IUserService> _users = new();
    private readonly FakeUnitOfWork _uow;

    public ReportServiceTests()
    {
        _uow = new FakeUnitOfWork(_events.Object, _bookings.Object);
    }

    private ReportService CreateSut(ICurrentUserService user) => new(_uow, user, _users.Object, new FakeClock());

    [Fact]
    public async Task Dashboard_ComputesTotalsAndUtilisation_IgnoringCancelledEvents()
    {
        var published = PublishedEvent(capacity: 10, confirmed: 5);
        var draft = DraftEvent(capacity: 10);
        var cancelled = PublishedEvent(capacity: 100);
        cancelled.Cancel(Now);

        _events.Setup(e => e.GetForReportAsync(OrganiserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { published, draft, cancelled });
        _bookings.Setup(b => b.GetCountsAsync(OrganiserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new EventBookingCounts(published.Id, Confirmed: 5, Waitlisted: 2, Cancelled: 1, Attended: 3),
                new EventBookingCounts(cancelled.Id, Confirmed: 0, Waitlisted: 0, Cancelled: 7, Attended: 0)
            });

        var dashboard = await CreateSut(FakeCurrentUser.Organiser()).GetDashboardAsync();

        Assert.Equal(3, dashboard.TotalEvents);
        Assert.Equal(1, dashboard.PublishedEvents);
        Assert.Equal(1, dashboard.DraftEvents);
        Assert.Equal(1, dashboard.CancelledEvents);
        Assert.Equal(1, dashboard.UpcomingEvents);
        Assert.Equal(20, dashboard.TotalCapacity);      // 10 + 10, cancelled excluded
        Assert.Equal(5, dashboard.TotalRegistrations);
        Assert.Equal(2, dashboard.TotalWaitlisted);
        Assert.Equal(8, dashboard.TotalCancellations);
        Assert.Equal(3, dashboard.TotalAttended);
        Assert.Equal(25.0, dashboard.CapacityUtilisationPercent);

        var publishedStats = dashboard.Events.Single(e => e.EventId == published.Id);
        Assert.Equal(50.0, publishedStats.UtilisationPercent);
    }

    [Fact]
    public async Task Dashboard_AsSuperAdmin_RequestsAllEvents()
    {
        _events.Setup(e => e.GetForReportAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Event>());

        var dashboard = await CreateSut(FakeCurrentUser.Admin()).GetDashboardAsync();

        Assert.Equal(0, dashboard.TotalEvents);
        Assert.Equal(0, dashboard.CapacityUtilisationPercent);
        _events.Verify(e => e.GetForReportAsync(null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Dashboard_AsParticipant_ThrowsForbidden()
    {
        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => CreateSut(FakeCurrentUser.Participant()).GetDashboardAsync());
    }

    [Fact]
    public async Task AttendanceReport_ListsParticipantsWithWaitlistPositions()
    {
        var ev = PublishedEvent(capacity: 1, confirmed: 1);
        _events.Setup(e => e.GetByIdAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ev);

        var confirmed = Booking.CreateConfirmed(ev.Id, "u1", Now);
        confirmed.MarkAttendance(true, Now);
        var waitlistSecond = Booking.CreateWaitlisted(ev.Id, "u3", Now.AddMinutes(10));
        var waitlistFirst = Booking.CreateWaitlisted(ev.Id, "u2", Now.AddMinutes(5));
        _bookings.Setup(b => b.GetByEventAsync(ev.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { confirmed, waitlistSecond, waitlistFirst });

        _users.Setup(u => u.GetSummariesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, UserSummaryDto>
            {
                ["u1"] = new("u1", "Asha", "asha@test.com"),
                ["u2"] = new("u2", "Ravi", "ravi@test.com"),
                ["u3"] = new("u3", "Meera", "meera@test.com")
            });

        var report = await CreateSut(FakeCurrentUser.Organiser()).GetAttendanceReportAsync(ev.Id);

        Assert.Equal(1, report.Confirmed);
        Assert.Equal(2, report.Waitlisted);
        Assert.Equal(1, report.Attended);
        Assert.Equal(100.0, report.AttendanceRatePercent);
        Assert.Equal(1, report.Attendees.Single(a => a.UserId == "u2").WaitlistPosition);
        Assert.Equal(2, report.Attendees.Single(a => a.UserId == "u3").WaitlistPosition);
        Assert.Equal("Asha", report.Attendees.Single(a => a.UserId == "u1").FullName);
    }

    [Fact]
    public async Task AttendanceReport_ForAnotherOrganisersEvent_ThrowsForbidden()
    {
        var ev = PublishedEvent(organiserId: OtherOrganiserId);
        _events.Setup(e => e.GetByIdAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ev);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => CreateSut(FakeCurrentUser.Organiser()).GetAttendanceReportAsync(ev.Id));
    }

    [Fact]
    public async Task SystemReport_OnlyForSuperAdmin()
    {
        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => CreateSut(FakeCurrentUser.Organiser()).GetSystemReportAsync());

        _events.Setup(e => e.GetForReportAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<Event>());
        _users.Setup(u => u.GetRoleCountsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, int>
            {
                [Roles.SuperAdmin] = 1,
                [Roles.EventOrganiser] = 2,
                [Roles.Participant] = 7
            });

        var report = await CreateSut(FakeCurrentUser.Admin()).GetSystemReportAsync();

        Assert.Equal(10, report.TotalUsers);
        Assert.Equal(7, report.UsersByRole[Roles.Participant]);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 3, 33.33)]
    [InlineData(5, 5, 100)]
    public void Percent_RoundsToTwoDecimals_AndHandlesZero(int part, int whole, double expected)
    {
        Assert.Equal(expected, ReportService.Percent(part, whole));
    }
}
