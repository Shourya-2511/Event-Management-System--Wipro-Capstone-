using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Interfaces;
using EventManagement.Domain.Constants;
using EventManagement.Domain.Entities;

namespace EventManagement.Application.Common;

/// <summary>Resource-level (ownership) authorization checks shared by services.</summary>
public static class AccessGuard
{
    public static string RequireUserId(this ICurrentUserService user) =>
        string.IsNullOrEmpty(user.UserId)
            ? throw new AuthenticationFailedException("You must be signed in.")
            : user.UserId!;

    public static bool IsAdmin(this ICurrentUserService user) => user.IsInRole(Roles.SuperAdmin);

    /// <summary>SuperAdmin manages every event; an organiser only their own.</summary>
    public static bool CanManage(this ICurrentUserService user, Event ev) =>
        user.IsAdmin() ||
        (user.IsInRole(Roles.EventOrganiser) && ev.OrganiserId == user.UserId);

    public static void EnsureCanManage(this ICurrentUserService user, Event ev)
    {
        if (!user.CanManage(ev))
        {
            throw new ForbiddenAccessException("You can only manage events that you organise.");
        }
    }

    public static void EnsureOrganiserOrAdmin(this ICurrentUserService user)
    {
        if (!user.IsAdmin() && !user.IsInRole(Roles.EventOrganiser))
        {
            throw new ForbiddenAccessException("Only event organisers or administrators can do this.");
        }
    }
}
