using System.Security.Claims;
using System.Text;
using Backend.UnitTests.TestSupport;
using EventManagement.Domain.Constants;
using EventManagement.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Backend.UnitTests.Infrastructure;

public class JwtTokenServiceTests
{
    private const string SigningKey = "test-signing-key-at-least-32-characters-long";

    private static JwtSettings CreateSettings(int expiryMinutes = 60) => new()
    {
        Key = SigningKey,
        Issuer = "EventManagement.API",
        Audience = "EventManagement.Client",
        ExpiryMinutes = expiryMinutes
    };

    [Fact]
    public async Task CreateToken_ValidatesWithMapInboundClaimsDisabled_AndPreservesRoleClaim()
    {
        var clock = new FakeClock { UtcNow = DateTime.UtcNow };
        var sut = new JwtTokenService(Options.Create(CreateSettings(60)), clock);
        var user = new ApplicationUser
        {
            Id = "user-123",
            Email = "olivia@xyzevents.local",
            UserName = "olivia@xyzevents.local",
            FullName = "Olivia Organiser"
        };

        var (token, expiresAt) = sut.CreateToken(user, Roles.EventOrganiser);

        Assert.Equal(clock.UtcNow.AddMinutes(60), expiresAt);

        // Mirrors DependencyInjection.AddIdentityAndJwt (.NET 8 JsonWebTokenHandler + MapInboundClaims = false).
        var handler = new JsonWebTokenHandler { MapInboundClaims = false };
        var validation = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "EventManagement.API",
            ValidateAudience = true,
            ValidAudience = "EventManagement.Client",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "name",
            RoleClaimType = "role"
        });

        Assert.True(validation.IsValid);
        var principal = new ClaimsPrincipal(validation.ClaimsIdentity);
        Assert.True(principal.IsInRole(Roles.EventOrganiser));
        Assert.False(principal.IsInRole(Roles.SuperAdmin));
        Assert.Equal("Olivia Organiser", principal.Identity?.Name);
        Assert.Equal("user-123", principal.FindFirst("sub")?.Value);
        Assert.Equal(Roles.EventOrganiser, principal.FindFirst("role")?.Value);
    }

    [Fact]
    public void CreateToken_UsesConfiguredExpiryMinutes()
    {
        var clock = new FakeClock { UtcNow = TestData.Now };
        var sut = new JwtTokenService(Options.Create(CreateSettings(15)), clock);
        var user = new ApplicationUser { Id = "u1", Email = "u1@test.local", FullName = "User One" };

        var (token, expiresAt) = sut.CreateToken(user, Roles.Participant);

        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.Equal(TestData.Now.AddMinutes(15), expiresAt);
    }
}
