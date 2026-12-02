using EventManagement.Application.Common;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
[Produces("application/json")]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _notifications;
    private readonly ICurrentUserService _currentUser;

    public NotificationsController(INotificationService notifications, ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _currentUser = currentUser;
    }

    /// <summary>Latest notifications for the caller (booking confirmations, reminders, alerts).</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> Mine([FromQuery] int take = 50, CancellationToken ct = default) =>
        Ok(await _notifications.GetForUserAsync(_currentUser.RequireUserId(), take, ct));

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await _notifications.MarkAsReadAsync(id, _currentUser.RequireUserId(), ct);
        return NoContent();
    }
}
