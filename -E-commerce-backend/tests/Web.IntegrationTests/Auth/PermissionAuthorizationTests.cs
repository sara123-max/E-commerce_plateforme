using System.Security.Claims;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Tenancy;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace CleanArchitecture.Web.IntegrationTests.Auth;

public class PermissionAuthorizationTests
{
    private static readonly ClaimsPrincipal SignedIn =
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-1")], authenticationType: "Test"));

    private static readonly ClaimsPrincipal SuperAdmin =
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "admin-1"), new Claim(ClaimTypes.Role, Roles.SuperAdmin)],
            authenticationType: "Test"));

    private static async Task<bool> IsAllowed(ClaimsPrincipal user, int? storeId, StoreRole? role, string permission)
    {
        var tenant = new TenantContext();
        if (storeId is not null)
        {
            tenant.SetStore(storeId.Value);
        }

        var membership = new CurrentMembership();
        if (role is not null)
        {
            membership.SetRole(role.Value);
        }

        var requirement = new PermissionRequirement(permission);
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);

        await new PermissionAuthorizationHandler(tenant, membership).HandleAsync(context);
        return context.HasSucceeded;
    }

    [Test]
    public async Task The_owner_has_every_permission_in_their_shop()
    {
        foreach (var permission in Permissions.All)
        {
            (await IsAllowed(SignedIn, 5, StoreRole.Owner, permission)).ShouldBeTrue(permission);
        }
    }

    [TestCase(StoreRole.ProductManager, Permissions.ProductsWrite, true)]
    [TestCase(StoreRole.ProductManager, Permissions.OrdersRead, false)]
    [TestCase(StoreRole.OrderManager, Permissions.OrdersStatusUpdate, true)]
    [TestCase(StoreRole.OrderManager, Permissions.ProductsWrite, false)]
    [TestCase(StoreRole.CustomerService, Permissions.CustomersManage, true)]
    [TestCase(StoreRole.Administrator, Permissions.SubscriptionManage, false)]
    public async Task Staff_permissions_follow_the_matrix(StoreRole role, string permission, bool expected)
    {
        (await IsAllowed(SignedIn, 5, role, permission)).ShouldBe(expected);
    }

    [Test]
    public async Task Without_a_resolved_shop_nothing_is_allowed()
    {
        (await IsAllowed(SignedIn, storeId: null, role: null, Permissions.ProductsRead)).ShouldBeFalse();
    }

    [Test]
    public async Task A_customer_has_no_shop_permission()
    {
        (await IsAllowed(SignedIn, 5, role: null, Permissions.ProductsRead)).ShouldBeFalse();
    }

    [Test]
    public async Task The_super_admin_is_not_treated_as_a_shop_owner()
    {
        (await IsAllowed(SuperAdmin, storeId: null, role: null, Permissions.ProductsWrite)).ShouldBeFalse();
    }

    [Test]
    public async Task An_anonymous_visitor_has_no_permission_even_with_a_shop()
    {
        (await IsAllowed(new ClaimsPrincipal(new ClaimsIdentity()), 5, StoreRole.Owner, Permissions.ProductsRead)).ShouldBeFalse();
    }

    [Test]
    public async Task Permission_policies_are_built_only_for_known_codes()
    {
        var provider = new PermissionPolicyProvider(Microsoft.Extensions.Options.Options.Create(new AuthorizationOptions()));

        var policy = await provider.GetPolicyAsync(AuthorizationPolicies.ForPermission(Permissions.ProductsWrite));
        policy.ShouldNotBeNull();
        policy.Requirements.OfType<PermissionRequirement>().Single().Permission.ShouldBe(Permissions.ProductsWrite);

        (await provider.GetPolicyAsync(AuthorizationPolicies.ForPermission("everything.please"))).ShouldBeNull();
    }
}
