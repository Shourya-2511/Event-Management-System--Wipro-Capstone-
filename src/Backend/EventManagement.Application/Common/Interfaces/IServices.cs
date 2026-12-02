using EventManagement.Application.DTOs;
using EventManagement.Domain.Enums;

namespace EventManagement.Application.Common.Interfaces;

/// <summary>Abstraction over the clock so business rules are testable.</summary>
public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}

/// <summary>The authenticated caller (populated from the JWT in the API layer).</summary>
public interface ICurrentUserService
{
    string? UserId { get; }
    string? Role { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
}

/// <summary>
/// Sends user notifications. The default implementation persists to the
/// Notifications table and writes a structured log entry; SMTP is used when configured.
/// </summary>
public interface INotificationService
{
    Task SendAsync(
        string userId,
        NotificationType type,
        string subject,
        string message,
        Guid? eventId = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<NotificationDto>> GetForUserAsync(string userId, int take, CancellationToken ct = default);

    Task MarkAsReadAsync(Guid notificationId, string userId, CancellationToken ct = default);
}

/// <summary>Identity-backed authentication operations (implemented in Infrastructure).</summary>
public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
    Task<UserDto> GetProfileAsync(string userId, CancellationToken ct = default);
    Task<UserDto> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken ct = default);
    Task ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken ct = default);
}

/// <summary>User administration and lookups (implemented in Infrastructure).</summary>
public interface IUserService
{
    Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(string? search, string? role, CancellationToken ct = default);
    Task<AdminUserDto> ChangeRoleAsync(string userId, string newRole, string actingAdminId, CancellationToken ct = default);
    Task<AdminUserDto> SetActiveAsync(string userId, bool isActive, string actingAdminId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, UserSummaryDto>> GetSummariesAsync(IEnumerable<string> userIds, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, int>> GetRoleCountsAsync(CancellationToken ct = default);
}
