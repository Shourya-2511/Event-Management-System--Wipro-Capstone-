using EventManagement.Application.Common.Models;
using EventManagement.Application.DTOs;
using EventManagement.Application.Services;
using EventManagement.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/events")]
[Produces("application/json")]
public sealed class EventsController : ControllerBase
{
    private readonly IEventService _events;
    private readonly IBookingService _bookings;
    private readonly IReportService _reports;

    public EventsController(IEventService events, IBookingService bookings, IReportService reports)
    {
        _events = events;
        _bookings = bookings;
        _reports = reports;
    }

    /// <summary>Public catalogue of published upcoming events (search + category/date filters).</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResult<EventDto>>> Browse([FromQuery] EventQuery query, CancellationToken ct) =>
        Ok(await _events.BrowseAsync(query, ct));

    /// <summary>Events managed by the caller (organiser: own events, SuperAdmin: all), any status.</summary>
    [HttpGet("managed")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<PagedResult<EventDto>>> Managed([FromQuery] EventQuery query, CancellationToken ct) =>
        Ok(await _events.GetManagedAsync(query, ct));

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<EventDto>> GetById(Guid id, CancellationToken ct) =>
        Ok(await _events.GetByIdAsync(id, ct));

    [HttpPost]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    [ProducesResponseType(typeof(EventDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<EventDto>> Create(CreateEventRequest request, CancellationToken ct)
    {
        var created = await _events.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<EventDto>> Update(Guid id, UpdateEventRequest request, CancellationToken ct) =>
        Ok(await _events.UpdateAsync(id, request, ct));

    [HttpPost("{id:guid}/publish")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<EventDto>> Publish(Guid id, CancellationToken ct) =>
        Ok(await _events.PublishAsync(id, ct));

    /// <summary>Cancels the event and every active booking (participants are notified).</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<EventDto>> Cancel(Guid id, CancellationToken ct) =>
        Ok(await _events.CancelAsync(id, ct));

    [HttpPost("{id:guid}/complete")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<EventDto>> Complete(Guid id, CancellationToken ct) =>
        Ok(await _events.CompleteAsync(id, ct));

    /// <summary>Deletes an event that has no active bookings (otherwise cancel it).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _events.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Participants / attendance list for an event.</summary>
    [HttpGet("{id:guid}/attendance")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<AttendanceReportDto>> Attendance(Guid id, CancellationToken ct) =>
        Ok(await _reports.GetAttendanceReportAsync(id, ct));

    [HttpPut("{id:guid}/bookings/{bookingId:guid}/attendance")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<IActionResult> MarkAttendance(Guid id, Guid bookingId, MarkAttendanceRequest request, CancellationToken ct)
    {
        await _bookings.MarkAttendanceAsync(id, bookingId, request.Attended, ct);
        return NoContent();
    }
}
