using EventManagement.Domain.Common;
using EventManagement.Domain.Enums;

namespace EventManagement.Domain.Entities;

/// <summary>
/// A notification persisted for a user (booking confirmation, cancellation alert,
/// event reminder ...). Doubles as an audit log of every message the system sent.
/// </summary>
public class Notification : BaseEntity
{
    // Required by EF Core
    private Notification()
    {
    }

    public string UserId { get; private set; } = string.Empty;
    public NotificationType Type { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public Guid? EventId { get; private set; }
    public bool IsRead { get; private set; }

    public static Notification Create(
        string userId,
        NotificationType type,
        string subject,
        string message,
        Guid? eventId,
        DateTime utcNow) => new()
    {
        UserId = userId,
        Type = type,
        Subject = subject,
        Message = message,
        EventId = eventId,
        CreatedAt = utcNow
    };

    public void MarkAsRead(DateTime utcNow)
    {
        IsRead = true;
        Touch(utcNow);
    }
}
