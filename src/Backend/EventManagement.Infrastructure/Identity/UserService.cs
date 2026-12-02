using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.DTOs;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Identity;

public sealed class UserService : IUserService
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notifications;
    private readonly ILogger<UserService> _logger;

    public UserService(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        INotificationService notifications,
        ILogger<UserService> logger)
    {
        _db = db;
        _userManager = userManager;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(string? search, string? role, CancellationToken ct = default)
    {
        var query =
            from u in _db.Users.AsNoTracking()
            join ur in _db.UserRoles on u.Id equals ur.UserId into userRoles
            from ur in userRoles.DefaultIfEmpty()
            join r in _db.Roles on ur.RoleId equals r.Id into roles
            from r in roles.DefaultIfEmpty()
            select new
            {
                u.Id,
                u.Email,
                u.FullName,
                u.IsActive,
                u.CreatedAt,
                RoleName = r != null ? r.Name : null
            };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(x =>
                (x.Email != null && x.Email.ToLower().Contains(term)) ||
                x.FullName.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            query = query.Where(x => x.RoleName == role);
        }

        var rows = await query.OrderBy(x => x.FullName).ToListAsync(ct);

        return rows
            .Select(x => new AdminUserDto(
                x.Id,
                x.Email ?? string.Empty,
                x.FullName,
                x.RoleName ?? Roles.Participant,
                x.IsActive,
                x.CreatedAt))
            .ToList();
    }

    public async Task<AdminUserDto> ChangeRoleAsync(string userId, string newRole, string actingAdminId, CancellationToken ct = default)
    {
        if (!Roles.Assignable.Contains(newRole))
        {
            throw new RequestValidationException("Role", $"Role must be one of: {string.Join(", ", Roles.Assignable)}.");
        }

        if (userId == actingAdminId)
        {
            throw new ConflictException("You cannot change your own role.");
        }

        var user = await _userManager.FindByIdAsync(userId) ?? throw new NotFoundException("User", userId);
        var currentRoles = await _userManager.GetRolesAsync(user);

        if (currentRoles.Contains(Roles.SuperAdmin))
        {
            throw new ForbiddenAccessException("The SuperAdmin account's role cannot be changed.");
        }

        if (currentRoles.Count > 0)
        {
            AuthService.EnsureSucceeded(await _userManager.RemoveFromRolesAsync(user, currentRoles));
        }

        AuthService.EnsureSucceeded(await _userManager.AddToRoleAsync(user, newRole));

        // Changing role invalidates existing tokens' assumptions; user simply logs in again.
        await _userManager.UpdateSecurityStampAsync(user);

        _logger.LogInformation("User {UserId} role changed to {Role} by {AdminId}", userId, newRole, actingAdminId);

        await _notifications.SendAsync(
            user.Id,
            NotificationType.RoleChanged,
            "Your role has been updated",
            $"An administrator changed your role to {newRole}. Please sign in again to access your new dashboard.",
            ct: ct);

        return new AdminUserDto(user.Id, user.Email ?? string.Empty, user.FullName, newRole, user.IsActive, user.CreatedAt);
    }

    public async Task<AdminUserDto> SetActiveAsync(string userId, bool isActive, string actingAdminId, CancellationToken ct = default)
    {
        if (userId == actingAdminId)
        {
            throw new ConflictException("You cannot deactivate your own account.");
        }

        var user = await _userManager.FindByIdAsync(userId) ?? throw new NotFoundException("User", userId);
        var roles = await _userManager.GetRolesAsync(user);
        if (roles.Contains(Roles.SuperAdmin))
        {
            throw new ForbiddenAccessException("The SuperAdmin account cannot be deactivated.");
        }

        user.IsActive = isActive;
        AuthService.EnsureSucceeded(await _userManager.UpdateAsync(user));

        return new AdminUserDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            roles.FirstOrDefault() ?? Roles.Participant,
            user.IsActive,
            user.CreatedAt);
    }

    public async Task<IReadOnlyDictionary<string, UserSummaryDto>> GetSummariesAsync(IEnumerable<string> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<string, UserSummaryDto>();
        }

        var users = await _db.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserSummaryDto(u.Id, u.FullName, u.Email ?? string.Empty))
            .ToListAsync(ct);

        return users.ToDictionary(u => u.Id);
    }

    public async Task<IReadOnlyDictionary<string, int>> GetRoleCountsAsync(CancellationToken ct = default)
    {
        var counts = await (
                from ur in _db.UserRoles
                join r in _db.Roles on ur.RoleId equals r.Id
                group ur by r.Name into g
                select new { Role = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var result = Roles.All.ToDictionary(r => r, _ => 0);
        foreach (var c in counts.Where(c => c.Role != null))
        {
            result[c.Role!] = c.Count;
        }

        return result;
    }
}
