using EventManagement.Application.Common.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Services;

/// <summary>
/// Periodically:
///  1. sends a reminder to every confirmed participant of events starting within the
///     next <c>Reminders:HoursBefore</c> hours (once per event), and
///  2. marks published events whose end date has passed as Completed.
/// Note: on the Azure F1 (Free) plan the app sleeps when idle, so the job runs whenever
/// the app is awake - acceptable for a capstone, use a WebJob/Function for production.
/// </summary>
public sealed class EventReminderBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EventReminderBackgroundService> _logger;
    private readonly TimeSpan _interval;
    private readonly int _hoursBefore;

    public EventReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<EventReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _interval = TimeSpan.FromMinutes(Math.Max(1, configuration.GetValue("Reminders:IntervalMinutes", 30)));
        _hoursBefore = Math.Max(1, configuration.GetValue("Reminders:HoursBefore", 24));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Give the app time to finish migrations / seeding on startup.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(_interval);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Event reminder job failed");
            }
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            return await timer.WaitForNextTickAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    internal async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var clock = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();
        var now = clock.UtcNow;

        // 1) Reminders
        var dueEvents = await uow.Events.GetDueForReminderAsync(now, now.AddHours(_hoursBefore), ct);
        foreach (var ev in dueEvents)
        {
            var bookings = await uow.Bookings.GetActiveByEventAsync(ev.Id, ct);
            var recipients = bookings
                .Where(b => b.Status == BookingStatus.Confirmed)
                .Select(b => b.UserId)
                .ToList();

            ev.MarkReminderSent(now);
            uow.Events.Update(ev);
            await uow.SaveChangesAsync(ct);

            foreach (var userId in recipients)
            {
                await notifications.SendAsync(
                    userId,
                    NotificationType.EventReminder,
                    $"Reminder: {ev.Title} starts soon",
                    $"'{ev.Title}' starts on {ev.StartDate:dd MMM yyyy HH:mm} UTC at {ev.Location}. See you there!",
                    ev.Id,
                    ct);
            }

            _logger.LogInformation("Sent {Count} reminders for event {EventId}", recipients.Count, ev.Id);
        }

        // 2) Auto-complete finished events
        var finished = await uow.Events.GetFinishedPublishedAsync(now, ct);
        foreach (var ev in finished)
        {
            ev.Complete(now);
            uow.Events.Update(ev);
        }

        if (finished.Count > 0)
        {
            await uow.SaveChangesAsync(ct);
            _logger.LogInformation("Marked {Count} event(s) as completed", finished.Count);
        }
    }
}
