using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class StoreMemberTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void The_owner_is_active_immediately()
    {
        var owner = StoreMember.CreateOwner("user-1", Now);

        owner.Role.ShouldBe(StoreRole.Owner);
        owner.Status.ShouldBe(MemberStatus.Active);
        owner.JoinedAt.ShouldBe(Now);
    }

    [Test]
    public void An_invited_member_waits_for_acceptance()
    {
        var member = StoreMember.Invite("user-2", StoreRole.ProductManager, Now);

        member.Status.ShouldBe(MemberStatus.Invited);
        member.IsActive.ShouldBeFalse();

        member.AcceptInvitation(Now.AddHours(1));

        member.IsActive.ShouldBeTrue();
        member.JoinedAt.ShouldBe(Now.AddHours(1));
    }

    [Test]
    public void An_invitation_can_be_accepted_only_once()
    {
        var member = StoreMember.Invite("user-2", StoreRole.OrderManager, Now);
        member.AcceptInvitation(Now);

        Should.Throw<DomainException>(() => member.AcceptInvitation(Now));
    }

    [Test]
    public void Nobody_can_be_invited_as_owner()
    {
        Should.Throw<DomainException>(() => StoreMember.Invite("user-2", StoreRole.Owner, Now));
    }

    [Test]
    public void A_member_cannot_be_promoted_to_owner()
    {
        var member = StoreMember.Invite("user-2", StoreRole.Administrator, Now);

        Should.Throw<DomainException>(() => member.ChangeRole(StoreRole.Owner));
    }

    [Test]
    public void The_owner_role_cannot_be_changed()
    {
        var owner = StoreMember.CreateOwner("user-1", Now);

        Should.Throw<DomainException>(() => owner.ChangeRole(StoreRole.Administrator));
    }

    [Test]
    public void The_owner_cannot_be_disabled()
    {
        var owner = StoreMember.CreateOwner("user-1", Now);

        Should.Throw<DomainException>(() => owner.Disable());
    }

    [Test]
    public void A_member_can_be_disabled_and_enabled_again()
    {
        var member = StoreMember.Invite("user-2", StoreRole.CustomerService, Now);
        member.AcceptInvitation(Now);

        member.Disable();
        member.IsActive.ShouldBeFalse();

        member.Enable();
        member.IsActive.ShouldBeTrue();
    }

    [Test]
    public void A_member_needs_an_account()
    {
        Should.Throw<DomainException>(() => StoreMember.CreateOwner(" ", Now));
    }
}
