using Backend.UnitTests.TestSupport;
using EventManagement.Application.Common;
using EventManagement.Application.Common.Exceptions;
using static Backend.UnitTests.TestSupport.TestData;

namespace Backend.UnitTests.Application;

public class AccessGuardTests
{
    [Fact]
    public void RequireUserId_WhenAnonymous_ThrowsAuthenticationFailed()
    {
        Assert.Throws<AuthenticationFailedException>(() => FakeCurrentUser.Anonymous().RequireUserId());
    }

    [Fact]
    public void RequireUserId_WhenSignedIn_ReturnsUserId()
    {
        Assert.Equal(ParticipantId, FakeCurrentUser.Participant().RequireUserId());
    }

    [Fact]
    public void CanManage_RespectsOwnershipAndAdminOverride()
    {
        var ev = DraftEvent(organiserId: OrganiserId);

        Assert.True(FakeCurrentUser.Admin().CanManage(ev));
        Assert.True(FakeCurrentUser.Organiser(OrganiserId).CanManage(ev));
        Assert.False(FakeCurrentUser.Organiser(OtherOrganiserId).CanManage(ev));
        Assert.False(FakeCurrentUser.Participant().CanManage(ev));
    }

    [Fact]
    public void EnsureCanManage_DifferentOrganiser_ThrowsForbidden()
    {
        var ev = DraftEvent(organiserId: OrganiserId);

        Assert.Throws<ForbiddenAccessException>(
            () => FakeCurrentUser.Organiser(OtherOrganiserId).EnsureCanManage(ev));
    }

    [Fact]
    public void EnsureOrganiserOrAdmin_BlocksParticipants_AndAllowsOrganiserOrAdmin()
    {
        Assert.Throws<ForbiddenAccessException>(() => FakeCurrentUser.Participant().EnsureOrganiserOrAdmin());

        FakeCurrentUser.Organiser().EnsureOrganiserOrAdmin();
        FakeCurrentUser.Admin().EnsureOrganiserOrAdmin();
    }
}
