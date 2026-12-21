using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class StaffInvitationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private static StaffInvitation Invitation(StoreRole role = StoreRole.ProductManager) =>
        StaffInvitation.Create(VerificationChannel.Email, "sami@mail.tn", role, "HASH-1", "owner-1", Now);

    [Test]
    public void A_new_invitation_is_pending_for_7_days_and_sent_once()
    {
        var invitation = Invitation();

        invitation.Status.ShouldBe(InvitationStatus.Pending);
        invitation.ExpiresAt.ShouldBe(Now.AddDays(7));
        invitation.SendCount.ShouldBe(1);
        invitation.IsOpenAt(Now.AddDays(7).AddSeconds(-1)).ShouldBeTrue();
        invitation.IsOpenAt(Now.AddDays(7)).ShouldBeFalse();
    }

    [Test]
    public void Nobody_can_be_invited_as_owner()
    {
        Should.Throw<DomainException>(() => Invitation(StoreRole.Owner));
        Should.Throw<DomainException>(() => Invitation((StoreRole)99));
    }

    [Test]
    public void An_invitation_is_accepted_once_and_never_after_expiry()
    {
        var expired = Invitation();
        Should.Throw<DomainException>(() => expired.Accept("user-2", Now.AddDays(8)));

        var invitation = Invitation();
        invitation.Accept("user-2", Now.AddHours(1));

        invitation.Status.ShouldBe(InvitationStatus.Accepted);
        invitation.AcceptedByUserId.ShouldBe("user-2");
        Should.Throw<DomainException>(() => invitation.Accept("user-2", Now.AddHours(2)));
    }

    [Test]
    public void A_revoked_invitation_cannot_be_accepted_or_resent()
    {
        var invitation = Invitation();
        invitation.Revoke("owner-1", Now);

        invitation.Status.ShouldBe(InvitationStatus.Revoked);
        Should.Throw<DomainException>(() => invitation.Accept("user-2", Now));
        Should.Throw<DomainException>(() => invitation.Resend("HASH-2", Now.AddHours(1)));
    }

    [Test]
    public void Resending_replaces_the_token_and_respects_the_cooldown_and_the_maximum()
    {
        var invitation = Invitation();

        Should.Throw<DomainException>(() => invitation.Resend("HASH-2", Now.AddSeconds(30)));

        var at = Now;
        for (var send = 2; send <= StaffInvitationPolicy.MaxSends; send++)
        {
            at = at.AddMinutes(2);
            invitation.Resend($"HASH-{send}", at);
        }

        invitation.SendCount.ShouldBe(StaffInvitationPolicy.MaxSends);
        invitation.TokenHash.ShouldBe($"HASH-{StaffInvitationPolicy.MaxSends}");
        invitation.ExpiresAt.ShouldBe(at.AddDays(7));
        Should.Throw<DomainException>(() => invitation.Resend("HASH-X", at.AddMinutes(2)));
    }

    [Test]
    public void Only_an_expired_pending_invitation_can_be_closed_as_expired()
    {
        var invitation = Invitation();
        Should.Throw<DomainException>(() => invitation.MarkExpired(Now.AddDays(1)));

        invitation.MarkExpired(Now.AddDays(7));
        invitation.Status.ShouldBe(InvitationStatus.Expired);
    }

    [Test]
    public void A_member_joining_from_an_invitation_is_active_with_the_invited_role()
    {
        var member = StoreMember.JoinFromInvitation("user-2", StoreRole.OrderManager, Now, Now.AddDays(1));

        member.Status.ShouldBe(MemberStatus.Active);
        member.Role.ShouldBe(StoreRole.OrderManager);
        member.InvitedAt.ShouldBe(Now);
        member.JoinedAt.ShouldBe(Now.AddDays(1));
        Should.Throw<DomainException>(() => StoreMember.JoinFromInvitation("user-3", StoreRole.Owner, Now, Now));
    }
}
