using EventManagement.Application.DTOs;
using EventManagement.Application.Services;
using EventManagement.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = Roles.OrganiserOrAdmin)]
[Produces("application/json")]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reports;

    public ReportsController(IReportService reports) => _reports = reports;

    /// <summary>
    /// Totals (events, registrations, waitlist, cancellations), capacity utilisation % and a
    /// per-event breakdown. Organisers see their own events, SuperAdmin sees all.
    /// </summary>
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardDto>> Dashboard(CancellationToken ct) =>
        Ok(await _reports.GetDashboardAsync(ct));

    /// <summary>Attendance list for one event.</summary>
    [HttpGet("events/{eventId:guid}/attendance")]
    public async Task<ActionResult<AttendanceReportDto>> Attendance(Guid eventId, CancellationToken ct) =>
        Ok(await _reports.GetAttendanceReportAsync(eventId, ct));
}
