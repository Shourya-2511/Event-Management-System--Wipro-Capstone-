using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Application.DTOs;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Backend.UnitTests.Infrastructure;

public class AuthServiceTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<IJwtTokenService> _tokens = new();
    private readonly Mock<INotificationService> _notifications = new();

    public AuthServiceTests()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        _userManager = new Mock<UserManager<ApplicationUser>>(
            store.Object,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            Mock.Of<IServiceProvider>(),
            NullLogger<UserManager<ApplicationUser>>.Instance);
    }

    private AuthService CreateSut(bool exposeResetToken = false)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FrontendUrl"] = "https://events.xyzevents.local",
                ["Auth:ExposeResetTokenInResponse"] = exposeResetToken.ToString()
            })
            .Build();

        return new AuthService(
            _userManager.Object,
            _tokens.Object,
            _notifications.Object,
            config,
            NullLogger<AuthService>.Instance);
    }

    [Fact]
    public async Task Register_NewUser_AssignsParticipantRole_SendsWelcome_AndReturnsToken()
    {
        _userManager.Setup(m => m.FindByEmailAsync("new@xyzevents.local")).ReturnsAsync((ApplicationUser?)null);
        _userManager.Setup(m => m.CreateAsync(It.IsAny<ApplicationUser>(), "Pass1234")).ReturnsAsync(IdentityResult.Success);
        _userManager.Setup(m => m.AddToRoleAsync(It.IsAny<ApplicationUser>(), Roles.Participant))
            .ReturnsAsync(IdentityResult.Success);
        _tokens.Setup(t => t.CreateToken(It.IsAny<ApplicationUser>(), Roles.Participant))
            .Returns(("jwt-token", DateTime.UtcNow.AddHours(2)));

        var response = await CreateSut().RegisterAsync(new RegisterRequest
        {
            FullName = "Asha Patel",
            Email = " new@xyzevents.local ",
            Password = "Pass1234"
        });

        Assert.Equal("jwt-token", response.Token);
        Assert.Equal(Roles.Participant, response.User.Role);
        Assert.Equal("new@xyzevents.local", response.User.Email);
        _notifications.Verify(n => n.SendAsync(
            It.IsAny<string>(), NotificationType.Welcome, It.IsAny<string>(), It.IsAny<string>(),
            null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ThrowsConflict()
    {
        _userManager.Setup(m => m.FindByEmailAsync("dup@xyzevents.local"))
            .ReturnsAsync(new ApplicationUser { Email = "dup@xyzevents.local" });

        await Assert.ThrowsAsync<ConflictException>(() => CreateSut().RegisterAsync(new RegisterRequest
        {
            FullName = "Dup User",
            Email = "dup@xyzevents.local",
            Password = "Pass1234"
        }));
    }

    [Fact]
    public async Task Login_DeactivatedUser_ThrowsAuthenticationFailed()
    {
        _userManager.Setup(m => m.FindByEmailAsync("off@xyzevents.local"))
            .ReturnsAsync(new ApplicationUser { Email = "off@xyzevents.local", IsActive = false });

        var ex = await Assert.ThrowsAsync<AuthenticationFailedException>(() => CreateSut().LoginAsync(new LoginRequest
        {
            Email = "off@xyzevents.local",
            Password = "Pass1234"
        }));

        Assert.Contains("deactivated", ex.Message);
    }

    [Fact]
    public async Task Login_WrongPassword_RecordsFailedAttempt_AndThrowsAuthenticationFailed()
    {
        var user = new ApplicationUser { Id = "u1", Email = "u1@xyzevents.local", IsActive = true };
        _userManager.Setup(m => m.FindByEmailAsync("u1@xyzevents.local")).ReturnsAsync(user);
        _userManager.Setup(m => m.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManager.Setup(m => m.CheckPasswordAsync(user, "Wrong123")).ReturnsAsync(false);
        _userManager.Setup(m => m.AccessFailedAsync(user)).ReturnsAsync(IdentityResult.Success);

        await Assert.ThrowsAsync<AuthenticationFailedException>(() => CreateSut().LoginAsync(new LoginRequest
        {
            Email = "u1@xyzevents.local",
            Password = "Wrong123"
        }));

        _userManager.Verify(m => m.AccessFailedAsync(user), Times.Once);
    }

    [Fact]
    public async Task ForgotAndResetPassword_EncodesAndDecodesTokenRoundTrip()
    {
        var user = new ApplicationUser { Id = "u1", Email = "u1@xyzevents.local", IsActive = true };
        _userManager.Setup(m => m.FindByEmailAsync("u1@xyzevents.local")).ReturnsAsync(user);
        _userManager.Setup(m => m.GeneratePasswordResetTokenAsync(user)).ReturnsAsync("raw+reset/token==");
        _userManager.Setup(m => m.ResetPasswordAsync(user, "raw+reset/token==", "NewPass123"))
            .ReturnsAsync(IdentityResult.Success);
        _userManager.Setup(m => m.ResetAccessFailedCountAsync(user)).ReturnsAsync(IdentityResult.Success);
        _userManager.Setup(m => m.SetLockoutEndDateAsync(user, null)).ReturnsAsync(IdentityResult.Success);

        var sut = CreateSut(exposeResetToken: true);
        var forgot = await sut.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "u1@xyzevents.local" });

        Assert.NotNull(forgot.ResetToken);

        await sut.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "u1@xyzevents.local",
            Token = forgot.ResetToken!,
            NewPassword = "NewPass123"
        });

        _userManager.Verify(m => m.ResetPasswordAsync(user, "raw+reset/token==", "NewPass123"), Times.Once);
    }
}
