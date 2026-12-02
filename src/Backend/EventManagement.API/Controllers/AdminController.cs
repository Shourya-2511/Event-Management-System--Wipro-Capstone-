using EventManagement.Application.Common;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.DTOs;
using EventManagement.Application.Services;
using EventManagement.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.SuperAdmin)]
[Produces("application/json")]
public sealed class AdminController : ControllerBase
{
    private readonly IUserService _users;
    private readonly IReportService _reports;
    private readonly ICurrentUserService _currentUser;

    public AdminController(IUserService users, IReportService reports, ICurrentUserService currentUser)
    {
        _users = users;
        _reports = reports;
        _currentUser = currentUser;
    }

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> Users(
        [FromQuery] string? search,
        [FromQuery] string? role,
        CancellationToken ct) =>
        Ok(await _users.GetUsersAsync(search, role, ct));

    /// <summary>Assign EventOrganiser or Participant to a user.</summary>
    [HttpPut("users/{id}/role")]
    public async Task<ActionResult<AdminUserDto>> ChangeRole(string id, ChangeRoleRequest request, CancellationToken ct) =>
        Ok(await _users.ChangeRoleAsync(id, request.Role, _currentUser.RequireUserId(), ct));

    /// <summary>Activate / deactivate a user account (deactivated users cannot log in).</summary>
    [HttpPut("users/{id}/status")]
    public async Task<ActionResult<AdminUserDto>> SetStatus(string id, SetUserStatusRequest request, CancellationToken ct) =>
        Ok(await _users.SetActiveAsync(id, request.IsActive, _currentUser.RequireUserId(), ct));

    /// <summary>System-wide report: dashboard for all events + users per role.</summary>
    [HttpGet("reports/system")]
    public async Task<ActionResult<SystemReportDto>> SystemReport(CancellationToken ct) =>
        Ok(await _reports.GetSystemReportAsync(ct));
}
