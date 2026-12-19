using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Infrastructure.Data.Interceptors;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Tenancy;

/// <summary>
/// Write-side isolation rules, tested on the change tracker only (nothing is sent to a database).
/// The same rules are proven against a real PostgreSQL database in the isolation tests (step 6).
/// </summary>
public class TenantRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    private static ApplicationDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=change_tracker_only_no_connection")
            .Options);

    private static StoreMember ExistingMember(int id, int storeId)
    {
        var member = StoreMember.Invite($"user-{id}", StoreRole.ProductManager, Now);
        member.Id = id;
        member.StoreId = storeId;
        return member;
    }

    [Test]
    public void A_new_row_is_stamped_with_the_current_shop()
    {
        using var context = NewContext();
        var member = StoreMember.Invite("user-1", StoreRole.OrderManager, Now);
        context.StoreMembers.Add(member);

        TenantRules.Apply(context, currentStoreId: 5);

        member.StoreId.ShouldBe(5);
    }

    [Test]
    public void A_new_row_for_another_shop_is_rejected()
    {
        using var context = NewContext();
        var member = StoreMember.Invite("user-1", StoreRole.OrderManager, Now);
        member.StoreId = 7;
        context.StoreMembers.Add(member);

        Should.Throw<TenantIsolationException>(() => TenantRules.Apply(context, currentStoreId: 5));
    }

    [Test]
    public void Nothing_tenant_owned_can_be_written_without_a_current_shop()
    {
        using var context = NewContext();
        context.StoreMembers.Add(StoreMember.Invite("user-1", StoreRole.OrderManager, Now));

        Should.Throw<TenantIsolationException>(() => TenantRules.Apply(context, currentStoreId: null));
    }

    [Test]
    public void Updating_a_row_of_another_shop_is_rejected()
    {
        using var context = NewContext();
        var member = ExistingMember(id: 1, storeId: 7);
        context.StoreMembers.Attach(member);
        member.AcceptInvitation(Now);

        Should.Throw<TenantIsolationException>(() => TenantRules.Apply(context, currentStoreId: 5));
    }

    [Test]
    public void Deleting_a_row_of_another_shop_is_rejected()
    {
        using var context = NewContext();
        var member = ExistingMember(id: 1, storeId: 7);
        context.StoreMembers.Attach(member);
        context.StoreMembers.Remove(member);

        Should.Throw<TenantIsolationException>(() => TenantRules.Apply(context, currentStoreId: 5));
    }

    [Test]
    public void The_shop_of_a_row_can_never_change()
    {
        using var context = NewContext();
        var member = ExistingMember(id: 1, storeId: 5);
        context.StoreMembers.Attach(member);
        member.StoreId = 6;

        Should.Throw<TenantIsolationException>(() => TenantRules.Apply(context, currentStoreId: 5));
    }

    [Test]
    public void Rows_of_the_current_shop_can_be_updated()
    {
        using var context = NewContext();
        var member = ExistingMember(id: 1, storeId: 5);
        context.StoreMembers.Attach(member);
        member.AcceptInvitation(Now);

        Should.NotThrow(() => TenantRules.Apply(context, currentStoreId: 5));
    }

    [Test]
    public void Platform_rows_are_not_affected()
    {
        using var context = NewContext();
        context.Stores.Add(Store.Create("Fashion", "fashion"));

        Should.NotThrow(() => TenantRules.Apply(context, currentStoreId: null));
    }
}
