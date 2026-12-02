namespace EventManagement.Infrastructure.Identity;

/// <summary>
/// Bound from the "Jwt" configuration section. In Azure set these as App Settings:
/// Jwt__Key, Jwt__Issuer, Jwt__Audience (double underscore = section separator).
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    /// <summary>HMAC-SHA256 signing key. Must be at least 32 characters. NEVER commit a real key.</summary>
    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = "EventManagement.API";

    public string Audience { get; set; } = "EventManagement.Client";

    public int ExpiryMinutes { get; set; } = 120;
}
