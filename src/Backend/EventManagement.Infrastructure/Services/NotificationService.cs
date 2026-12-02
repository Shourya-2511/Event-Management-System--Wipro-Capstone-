using System.Net;
using System.Net.Mail;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.DTOs;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventManagement.Infrastructure.Services;

public sealed class SmtpSettings
{
    public const string SectionName = "Smtp";

    /// <summary>When false (default) notifications are only stored in the DB and logged.</summary>
    public bool Enabled { get; set; }

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = "no-reply@xyzevents.local";
    public string FromName { get; set; } = "XYZ Events";
}

/// <summary>
/// Persists every notification to the Notifications table (visible in the app's
/// notification centre), writes a structured log line (visible in App Service logs /
/// Application Insights) and, when SMTP is configured, also emails the user.
/// Failures never break the business operation that triggered the notification.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly SmtpSettings _smtp;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        AppDbContext db,
        IDateTimeProvider clock,
        IOptions<SmtpSettings> smtp,
        ILogger<NotificationService> logger)
    {
        _db = db;
        _clock = clock;
        _smtp = smtp.Value;
        _logger = logger;
    }

    public async Task SendAsync(
        string userId,
        NotificationType type,
        string subject,
        string message,
        Guid? eventId = null,
        CancellationToken ct = default)
    {
        Notification? notification = null;
        try
        {
            notification = Notification.Create(userId, type, subject, message, eventId, _clock.UtcNow);
            _db.Notifications.Add(notification);
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "NOTIFICATION [{Type}] to user {UserId}: {Subject}",
                type,
                userId,
                subject);

            if (_smtp.Enabled && !string.IsNullOrWhiteSpace(_smtp.Host))
            {
                await SendEmailAsync(userId, subject, message, ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send {Type} notification to {UserId}", type, userId);

            // Do not leave a failed insert in the change tracker for the next SaveChanges.
            if (notification is not null && _db.Entry(notification).State == EntityState.Added)
            {
                _db.Entry(notification).State = EntityState.Detached;
            }
        }
    }

    public async Task<IReadOnlyList<NotificationDto>> GetForUserAsync(string userId, int take, CancellationToken ct = default) =>
        await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(Math.Clamp(take, 1, 200))
            .Select(n => new NotificationDto(n.Id, n.Type, n.Subject, n.Message, n.EventId, n.IsRead, n.CreatedAt))
            .ToListAsync(ct);

    public async Task MarkAsReadAsync(Guid notificationId, string userId, CancellationToken ct = default)
    {
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, ct);

        if (notification is null)
        {
            return;
        }

        notification.MarkAsRead(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
    }

    private async Task SendEmailAsync(string userId, string subject, string body, CancellationToken ct)
    {
        var email = await _db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        using var client = new SmtpClient(_smtp.Host, _smtp.Port)
        {
            EnableSsl = _smtp.EnableSsl,
            Credentials = new NetworkCredential(_smtp.UserName, _smtp.Password)
        };

        using var mail = new MailMessage
        {
            From = new MailAddress(_smtp.FromAddress, _smtp.FromName),
            Subject = subject,
            Body = body
        };
        mail.To.Add(email);

        await client.SendMailAsync(mail, ct);
    }
}
