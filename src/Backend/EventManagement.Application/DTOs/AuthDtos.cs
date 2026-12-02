using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs;

public sealed class RegisterRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 8)]
    public string Password { get; init; } = string.Empty;

    [Phone, StringLength(20)]
    public string? PhoneNumber { get; init; }
}

public sealed class LoginRequest
{
    [Required, EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;
}

public sealed class ForgotPasswordRequest
{
    [Required, EmailAddress]
    public string Email { get; init; } = string.Empty;
}

public sealed class ResetPasswordRequest
{
    [Required, EmailAddress]
    public string Email { get; init; } = string.Empty;

    /// <summary>Base64Url-encoded reset token from the reset email / notification.</summary>
    [Required]
    public string Token { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}

public sealed class UpdateProfileRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [Phone, StringLength(20)]
    public string? PhoneNumber { get; init; }
}

public sealed record UserDto(string Id, string Email, string FullName, string? PhoneNumber, string Role);

public sealed record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

/// <summary>
/// <see cref="ResetToken"/> is only populated when Auth:ExposeResetTokenInResponse = true
/// (local development without SMTP). In production the token is delivered via notification/email.
/// </summary>
public sealed record ForgotPasswordResponse(string Message, string? ResetToken);
