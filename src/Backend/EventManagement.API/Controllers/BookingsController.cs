using EventManagement.Application.DTOs;
using EventManagement.Application.Services;
using EventManagement.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
[Produces("application/json")]
public sealed class BookingsController : ControllerBase
{
    private readonly IBookingService _bookings;

    public BookingsController(IBookingService bookings) => _bookings = bookings;

    /// <summary>
    /// Books a seat. Returns status Confirmed, or Waitlisted (with position) when the event is full.
    /// 409 if the participant already has an active booking for the event.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.Participant)]
    [ProducesResponseType(typeof(BookingDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingDto>> Book(CreateBookingRequest request, CancellationToken ct)
    {
        var booking = await _bookings.BookAsync(request.EventId, ct);
        return StatusCode(StatusCodes.Status201Created, booking);
    }

    /// <summary>The caller's booking history (confirmed, waitlisted and cancelled).</summary>
    [HttpGet("mine")]
    [Authorize(Roles = Roles.Participant)]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> Mine(CancellationToken ct) =>
        Ok(await _bookings.GetMyBookingsAsync(ct));

    /// <summary>
    /// Cancels a booking. Participants may cancel their own; organisers/SuperAdmin may cancel
    /// bookings for events they manage. Frees the seat and promotes the next waitlisted participant.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<BookingDto>> Cancel(Guid id, CancellationToken ct) =>
        Ok(await _bookings.CancelAsync(id, ct));
}
