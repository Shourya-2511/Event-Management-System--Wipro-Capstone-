using Backend.UnitTests.TestSupport;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using static Backend.UnitTests.TestSupport.TestData;

namespace Backend.UnitTests.Infrastructure;

public class EventReminderBackgroundServiceTests
{
    private readonly Mock<IEventRepository> _events = new();
    private readonly Mock<IBookingRepository> _bookings = new();
    private readonly Mock<INotificationService> _notifications = new();
    private readonly FakeClock _clock = new();
    private readonly FakeUnitOfWork _uow;

    public EventReminderBackgroundServiceTests()
    {
        _uow = new FakeUnitOfWork(_events.Object, _bookings.Object);
    }

    [Fact]
    public async Task RunOnceAsync_SendsRemindersOnlyToConfirmedParticipants_AndCompletesFinishedEvents()
    {
        var dueEvent = PublishedEvent(capacity: 5, confirmed: 2);
        var finishedEvent = PublishedEvent(capacity: 5, confirmed: 1);

        var confirmed = Booking.CreateConfirmed(dueEvent.Id, ParticipantId, Now.AddDays(-1));
        var waitlisted = Booking.CreateWaitlisted(dueEvent.Id, OtherParticipantId, Now.AddDays(-1));

        _events.Setup(e => e.GetDueForReminderAsync(Now, Now.AddHours(24), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { dueEvent });
        _bookings.Setup(b => b.GetActiveByEventAsync(dueEvent.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { confirmed, waitlisted });
        _events.Setup(e => e.GetFinishedPublishedAsync(Now, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { finishedEvent });

        var services = new ServiceCollection();
        services.AddSingleton<IUnitOfWork>(_uow);
        services.AddSingleton(_notifications.Object);
        services.AddSingleton<IDateTimeProvider>(_clock);

        using var provider = services.BuildServiceProvider();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Reminders:HoursBefore"] = "24" })
            .Build();

        var sut = new EventReminderBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            config,
            NullLogger<EventReminderBackgroundService>.Instance);

        await sut.RunOnceAsync(CancellationToken.None);

        Assert.True(dueEvent.ReminderSent);
        Assert.Equal(EventStatus.Completed, finishedEvent.Status);
        _notifications.Verify(n => n.SendAsync(
            ParticipantId, NotificationType.EventReminder, It.IsAny<string>(), It.IsAny<string>(),
            dueEvent.Id, It.IsAny<CancellationToken>()), Times.Once);
        _notifications.Verify(n => n.SendAsync(
            OtherParticipantId, NotificationType.EventReminder, It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
