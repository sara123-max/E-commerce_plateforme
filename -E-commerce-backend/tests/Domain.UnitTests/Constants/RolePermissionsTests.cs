using CleanArchitecture.Domain.Constants;

namespace CleanArchitecture.Domain.UnitTests.Constants;

public class RolePermissionsTests
{
    [Test]
    public void Permission_codes_are_unique()
    {
        Permissions.All.Distinct().Count().ShouldBe(Permissions.All.Count);
    }

    [Test]
    public void Every_role_only_receives_known_permissions()
    {
        foreach (var role in Enum.GetValues<StoreRole>())
        {
            RolePermissions.For(role).ShouldBeSubsetOf(Permissions.All, role.ToString());
        }
    }

    [Test]
    public void The_owner_has_every_permission()
    {
        RolePermissions.For(StoreRole.Owner).ShouldBe(Permissions.All, ignoreOrder: true);
    }

    [Test]
    public void The_administrator_has_everything_except_the_subscription()
    {
        RolePermissions.For(StoreRole.Administrator)
            .ShouldBe(Permissions.All.Where(p => p != Permissions.SubscriptionManage), ignoreOrder: true);
    }

    [Test]
    public void Only_the_owner_manages_the_subscription()
    {
        Enum.GetValues<StoreRole>()
            .Where(r => RolePermissions.Has(r, Permissions.SubscriptionManage))
            .ShouldBe(new[] { StoreRole.Owner });
    }

    [Test]
    public void Only_owner_and_administrator_see_the_dashboard_kpis()
    {
        Enum.GetValues<StoreRole>()
            .Where(r => RolePermissions.Has(r, Permissions.DashboardView))
            .ShouldBe(new[] { StoreRole.Owner, StoreRole.Administrator }, ignoreOrder: true);
    }

    [Test]
    public void An_unknown_role_gets_nothing()
    {
        RolePermissions.For((StoreRole)999).ShouldBeEmpty();
    }

    // Spec 4.3.2 — operational roles.
    [TestCase(StoreRole.ProductManager, Permissions.ProductsWrite, true)]
    [TestCase(StoreRole.ProductManager, Permissions.InventoryManage, true)]
    [TestCase(StoreRole.ProductManager, Permissions.CouponsManage, false)]
    [TestCase(StoreRole.ProductManager, Permissions.OrdersRead, false)]
    [TestCase(StoreRole.ProductManager, Permissions.MembersManage, false)]
    [TestCase(StoreRole.OrderManager, Permissions.OrdersRead, true)]
    [TestCase(StoreRole.OrderManager, Permissions.OrdersStatusUpdate, true)]
    [TestCase(StoreRole.OrderManager, Permissions.OrdersInvoice, true)]
    [TestCase(StoreRole.OrderManager, Permissions.CustomersRead, true)]
    [TestCase(StoreRole.OrderManager, Permissions.CustomersManage, false)]
    [TestCase(StoreRole.OrderManager, Permissions.ProductsWrite, false)]
    [TestCase(StoreRole.CustomerService, Permissions.CustomersRead, true)]
    [TestCase(StoreRole.CustomerService, Permissions.CustomersManage, true)]
    [TestCase(StoreRole.CustomerService, Permissions.MessagesReply, true)]
    [TestCase(StoreRole.CustomerService, Permissions.OrdersComment, true)]
    [TestCase(StoreRole.CustomerService, Permissions.OrdersStatusUpdate, false)]
    [TestCase(StoreRole.CustomerService, Permissions.ProductsWrite, false)]
    public void Operational_roles_follow_the_spec(StoreRole role, string permission, bool expected)
    {
        RolePermissions.Has(role, permission).ShouldBe(expected);
    }

    [Test]
    public void Every_role_sees_the_subscription_state()
    {
        Enum.GetValues<StoreRole>().ShouldAllBe(r => RolePermissions.Has(r, Permissions.SubscriptionRead));
    }

    [Test]
    public void Platform_permissions_are_separate_and_only_for_the_super_admin()
    {
        PlatformPermissions.All.Distinct().Count().ShouldBe(PlatformPermissions.All.Count);
        PlatformPermissions.All.ShouldAllBe(p => p.StartsWith("platform.", StringComparison.Ordinal));
        PlatformPermissions.All.Intersect(Permissions.All).ShouldBeEmpty();

        PlatformPermissions.All.ShouldAllBe(p => PlatformPermissions.Has(new[] { Roles.SuperAdmin }, p));
        // A shop role name is not a platform role.
        PlatformPermissions.Has(new[] { "Owner", "Administrator" }, PlatformPermissions.PlansWrite).ShouldBeFalse();
        PlatformPermissions.Has(Array.Empty<string>(), PlatformPermissions.StoresRead).ShouldBeFalse();
    }
}
