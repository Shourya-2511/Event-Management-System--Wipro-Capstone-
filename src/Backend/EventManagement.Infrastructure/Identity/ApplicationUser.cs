using Microsoft.AspNetCore.Identity;

namespace EventManagement.Infrastructure.Identity;

/// <summary>
/// Identity user. Lives in Infrastructure so the Domain stays free of framework
/// dependencies; domain entities reference users by their string Id.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
