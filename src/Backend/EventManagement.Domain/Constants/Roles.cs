namespace EventManagement.Domain.Constants;

/// <summary>
/// The three application roles. Kept as constants so they can be used inside
/// [Authorize(Roles = ...)] attributes.
/// </summary>
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string EventOrganiser = "EventOrganiser";
    public const string Participant = "Participant";

    /// <summary>Roles allowed to manage events (comma separated for [Authorize]).</summary>
    public const string OrganiserOrAdmin = SuperAdmin + "," + EventOrganiser;

    public static readonly IReadOnlyList<string> All = new[] { SuperAdmin, EventOrganiser, Participant };

    /// <summary>Roles a SuperAdmin may assign through the admin API.</summary>
    public static readonly IReadOnlyList<string> Assignable = new[] { EventOrganiser, Participant };
}
