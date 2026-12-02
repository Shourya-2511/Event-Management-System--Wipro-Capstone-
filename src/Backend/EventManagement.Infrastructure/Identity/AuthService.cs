using System.Text;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.DTOs;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Identity;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _tokens;
    private readonly INotificationService _notifications;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        IJwtTokenService tokens,
        INotificationService notifications,
        IConfiguration configuration,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _tokens = tokens;
        _notifications = notifications;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim();
        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            throw new ConflictException("An account with this email already exists.");
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            PhoneNumber = request.PhoneNumber,
            CreatedAt = DateTime.UtcNow
        };

        // Self-registration always creates a Participant; a SuperAdmin can promote later.
        EnsureSucceeded(await _userManager.CreateAsync(user, request.Password));
        EnsureSucceeded(await _userManager.AddToRoleAsync(user, Roles.Participant));

        _logger.LogInformation("New participant registered: {UserId}", user.Id);

        await _notifications.SendAsync(
            user.Id,
            NotificationType.Welcome,
            "Welcome to XYZ Events",
            $"Hi {user.FullName}, your account is ready. Browse upcoming events and book your seat!",
            ct: ct);

        return BuildResponse(user, Roles.Participant);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            throw new AuthenticationFailedException();
        }

        if (!user.IsActive)
        {
            throw new AuthenticationFailedException("This account has been deactivated. Contact the administrator.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new AuthenticationFailedException("Too many failed attempts. Try again in a few minutes.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            await _userManager.AccessFailedAsync(user);
            throw new AuthenticationFailedException();
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        var role = await GetRoleAsync(user);
        return BuildResponse(user, role);
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        const string genericMessage = "If an account exists for that email, a password reset link has been sent.";

        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive)
        {
            // Do not reveal whether the email is registered.
            return new ForgotPasswordResponse(genericMessage, null);
        }

        var rawToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));

        var frontendUrl = (_configuration["FrontendUrl"] ?? "http://localhost:5173")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? "http://localhost:5173";
        var link = $"{frontendUrl.TrimEnd('/')}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={encodedToken}";

        await _notifications.SendAsync(
            user.Id,
            NotificationType.PasswordReset,
            "Reset your XYZ Events password",
            $"Use this link to reset your password (valid for a limited time): {link}",
            ct: ct);

        var expose = _configuration.GetValue<bool>("Auth:ExposeResetTokenInResponse");
        return new ForgotPasswordResponse(genericMessage, expose ? encodedToken : null);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim())
                   ?? throw new RequestValidationException("Token", "Invalid or expired reset token.");

        string rawToken;
        try
        {
            rawToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch (FormatException)
        {
            throw new RequestValidationException("Token", "Invalid or expired reset token.");
        }

        EnsureSucceeded(await _userManager.ResetPasswordAsync(user, rawToken, request.NewPassword));
        await _userManager.ResetAccessFailedCountAsync(user);
        await _userManager.SetLockoutEndDateAsync(user, null);
        _logger.LogInformation("Password reset for user {UserId}", user.Id);
    }

    public async Task<UserDto> GetProfileAsync(string userId, CancellationToken ct = default)
    {
        var user = await FindAsync(userId);
        return ToDto(user, await GetRoleAsync(user));
    }

    public async Task<UserDto> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await FindAsync(userId);
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber;
        EnsureSucceeded(await _userManager.UpdateAsync(user));
        return ToDto(user, await GetRoleAsync(user));
    }

    public async Task ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await FindAsync(userId);
        EnsureSucceeded(await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword));
    }

    private async Task<ApplicationUser> FindAsync(string userId) =>
        await _userManager.FindByIdAsync(userId) ?? throw new NotFoundException("User", userId);

    private async Task<string> GetRoleAsync(ApplicationUser user) =>
        (await _userManager.GetRolesAsync(user)).FirstOrDefault() ?? Roles.Participant;

    private AuthResponse BuildResponse(ApplicationUser user, string role)
    {
        var (token, expiresAt) = _tokens.CreateToken(user, role);
        return new AuthResponse(token, expiresAt, ToDto(user, role));
    }

    internal static UserDto ToDto(ApplicationUser user, string role) =>
        new(user.Id, user.Email ?? string.Empty, user.FullName, user.PhoneNumber, role);

    internal static void EnsureSucceeded(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return;
        }

        var errors = result.Errors
            .GroupBy(e => e.Code.Contains("Password", StringComparison.OrdinalIgnoreCase) ? "Password" : "Identity")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

        throw new RequestValidationException(errors);
    }
}
