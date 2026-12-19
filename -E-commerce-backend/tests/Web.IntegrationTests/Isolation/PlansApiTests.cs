using System.Net;
using CleanArchitecture.Application.Features.Plans;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>SaaS plans (US-055, US-061, D42, D50): public list, Super Admin management, validation, permissions.</summary>
public class PlansApiTests : SaasApiTestBase
{
    private const string AdminPath = "/api/v1/admin/plans";

    private static object PlanBody(
        string name = "Pro", decimal monthlyPrice = 200m, decimal yearlyPrice = 2000m, int? maxProducts = 500, int? maxUsers = 5,
        int sortOrder = 4, bool? isActive = null) =>
        new { name, monthlyPrice, yearlyPrice, maxProducts, maxUsers, sortOrder, isActive };

    [Test]
    public async Task Anyone_sees_the_active_plans_in_order_with_unlimited_as_null()
    {
        await EnterpriseAsync();
        await StarterAsync();
        await BusinessAsync();
        await PlanAsync("Ancien", 50m, 500m, 10, 1, isActive: false, sortOrder: 0);

        var response = await SendAsync(HttpMethod.Get, "/api/v1/plans", token: null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var plans = await ReadAsync<List<PlanDto>>(response);
        plans.Select(p => p.Name).ShouldBe(new[] { "Starter", "Business", "Enterprise" });
        plans[0].ShouldSatisfyAllConditions(
            p => p.MonthlyPrice.ShouldBe(110m),
            p => p.YearlyPrice.ShouldBe(1100m),
            p => p.MaxProducts.ShouldBe(100),
            p => p.MaxUsers.ShouldBe(2));
        plans[2].MaxProducts.ShouldBeNull();
        plans[2].MaxUsers.ShouldBeNull();
    }

    [Test]
    public async Task An_inactive_plan_is_not_found_for_merchants()
    {
        var old = await PlanAsync("Ancien", 50m, 500m, 10, 1, isActive: false);
        var starter = await StarterAsync();

        (await SendAsync(HttpMethod.Get, $"/api/v1/plans/{old}", token: null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"/api/v1/plans/{starter}", token: null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_super_admin_creates_updates_and_deactivates_a_plan_and_each_change_is_audited()
    {
        var admin = await AdminTokenAsync();

        var created = await SendAsync(HttpMethod.Post, AdminPath, admin, PlanBody(maxProducts: null, maxUsers: null));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var plan = (await ReadAsync<AdminPlanDto>(created)).Plan;
        plan.ShouldSatisfyAllConditions(
            p => p.Name.ShouldBe("Pro"),
            p => p.MaxProducts.ShouldBeNull(),
            p => p.MaxUsers.ShouldBeNull(),
            p => p.IsActive.ShouldBeTrue());

        var updated = await SendAsync(HttpMethod.Put, $"{AdminPath}/{plan.Id}", admin, PlanBody(monthlyPrice: 250.500m, maxProducts: 800));
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await ReadAsync<AdminPlanDto>(updated)).Plan.ShouldSatisfyAllConditions(
            p => p.MonthlyPrice.ShouldBe(250.500m),
            p => p.MaxProducts.ShouldBe(800));

        var disabled = await SendAsync(HttpMethod.Patch, $"{AdminPath}/{plan.Id}/status", admin, new { isActive = false });
        disabled.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<AdminPlanDto>(disabled)).Plan.IsActive.ShouldBeFalse();

        // Hidden from merchants, still listed for the Super Admin.
        (await ReadAsync<List<PlanDto>>(await SendAsync(HttpMethod.Get, "/api/v1/plans", token: null))).ShouldBeEmpty();
        (await ReadAsync<List<AdminPlanDto>>(await SendAsync(HttpMethod.Get, AdminPath, admin))).Single().Plan.Id.ShouldBe(plan.Id);

        await using var db = CreateContext(storeId: null);
        var actions = await db.AuditLogs.Where(a => a.EntityType == "Plan").OrderBy(a => a.Id).Select(a => a.Action).ToListAsync();
        actions.ShouldBe(new[] { AuditActions.PlanCreated, AuditActions.PlanUpdated, AuditActions.PlanDeactivated });
        var update = await db.AuditLogs.SingleAsync(a => a.Action == AuditActions.PlanUpdated);
        update.OldValues.ShouldNotBeNull().ShouldContain("200");
        update.NewValues.ShouldNotBeNull().ShouldContain("250.5");
        update.StoreId.ShouldBeNull();
    }

    [TestCase(0, 2000, "monthlyPrice")]
    [TestCase(-10, 2000, "monthlyPrice")]
    [TestCase(200, 0, "yearlyPrice")]
    [TestCase(200.0001, 2000, "monthlyPrice")]
    public async Task Invalid_prices_are_refused(decimal monthly, decimal yearly, string field)
    {
        var response = await SendAsync(HttpMethod.Post, AdminPath, await AdminTokenAsync(), PlanBody(monthlyPrice: monthly, yearlyPrice: yearly));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, field)).ShouldNotBeEmpty();
    }

    [TestCase(0, 5, "maxProducts")]
    [TestCase(-1, 5, "maxProducts")]
    [TestCase(500, 0, "maxUsers")]
    public async Task Invalid_limits_are_refused(int? products, int? users, string field)
    {
        var response = await SendAsync(HttpMethod.Post, AdminPath, await AdminTokenAsync(), PlanBody(maxProducts: products, maxUsers: users));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, field)).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Two_plans_cannot_have_the_same_name()
    {
        await StarterAsync();

        var response = await SendAsync(HttpMethod.Post, AdminPath, await AdminTokenAsync(), PlanBody(name: "starter"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "name")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Changing_a_plan_does_not_change_a_subscription_already_taken()
    {
        var plan = await BusinessAsync();
        var shop = await MerchantAsync("fashion");
        await PayAsync(shop, plan);

        var updated = await SendAsync(HttpMethod.Put, $"{AdminPath}/{plan}", await AdminTokenAsync(),
            PlanBody(name: "Business", monthlyPrice: 350m, yearlyPrice: 3500m, maxProducts: 50, maxUsers: 3));
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);

        var current = (await CurrentAsync(shop.Token)).Current.ShouldNotBeNull();
        current.ShouldSatisfyAllConditions(
            c => c.Price.ShouldBe(300m),
            c => c.MaxProducts.ShouldBe(1000),
            c => c.MaxUsers.ShouldBe(10));
    }

    [Test]
    public async Task Shop_roles_and_visitors_cannot_manage_plans()
    {
        var shop = await MerchantAsync("fashion"); // the Owner of a shop is not a platform administrator
        var plan = await StarterAsync();

        (await SendAsync(HttpMethod.Get, AdminPath, shop.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, AdminPath, shop.Token, PlanBody())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Put, $"{AdminPath}/{plan}", shop.Token, PlanBody())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Patch, $"{AdminPath}/{plan}/status", shop.Token, new { isActive = false }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, AdminPath, token: null, PlanBody())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        await using var db = CreateContext(storeId: null);
        (await db.Plans.SingleAsync()).IsActive.ShouldBeTrue();
    }

    [Test]
    public async Task Removing_the_super_admin_role_removes_the_access_at_once()
    {
        var admin = await AdminTokenAsync();
        (await SendAsync(HttpMethod.Get, AdminPath, admin)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using (var db = CreateContext(storeId: null))
        {
            await db.UserRoles.ExecuteDeleteAsync();
        }

        // Same valid token: the roles are re-read from the database on every request (D50).
        (await SendAsync(HttpMethod.Get, AdminPath, admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
