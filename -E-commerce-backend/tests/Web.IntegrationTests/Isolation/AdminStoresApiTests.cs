using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Admin;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Super Admin shop management (US-059, US-060, D40, D50): list with filters / sort / pages, details with usage,
/// suspension and reactivation and their effects on the storefront and the team.
/// </summary>
public class AdminStoresApiTests : SaasApiTestBase
{
    private const string Path = "/api/v1/admin/stores";

    private async Task<PagedResult<AdminStoreDto>> ListAsync(string query)
    {
        var response = await SendAsync(HttpMethod.Get, $"{Path}{query}", await AdminTokenAsync());
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<PagedResult<AdminStoreDto>>(response);
    }

    private async Task<(Merchant Fashion, Merchant Deco, Merchant Tech)> ThreeShopsAsync()
    {
        var business = await BusinessAsync();
        var fashion = await MerchantAsync("fashion"); // trial
        var deco = await MerchantAsync("deco");       // Business, paid
        var tech = await MerchantAsync("tech");       // trial, suspended
        await PayAsync(deco, business);
        (await SendAsync(HttpMethod.Post, $"{Path}/{tech.StoreId}/suspend", await AdminTokenAsync(), new { reason = "Impayé" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        return (fashion, deco, tech);
    }

    [Test]
    public async Task The_super_admin_lists_every_shop_with_its_subscription_state()
    {
        var (fashion, deco, tech) = await ThreeShopsAsync();

        var all = await ListAsync("");

        all.Total.ShouldBe(3);
        all.Items.Select(s => s.Subdomain).ShouldBe(new[] { "tech", "deco", "fashion" }); // newest first
        all.Items.Single(s => s.Id == deco.StoreId).ShouldSatisfyAllConditions(
            s => s.SubscriptionState.ShouldBe(AdminSubscriptionState.Active),
            s => s.PlanName.ShouldBe("Business"),
            s => s.SubscriptionEndsAt.ShouldNotBeNull());
        all.Items.Single(s => s.Id == fashion.StoreId).SubscriptionState.ShouldBe(AdminSubscriptionState.Trial);
        all.Items.Single(s => s.Id == tech.StoreId).Status.ShouldBe(StoreStatus.Suspended);
    }

    [Test]
    public async Task Shops_can_be_searched_filtered_sorted_and_paged()
    {
        var (fashion, deco, tech) = await ThreeShopsAsync();
        var businessId = (await ListAsync($"?subscriptionState=Active")).Items.Single().PlanId;

        (await ListAsync("?search=FASH")).Items.Single().Id.ShouldBe(fashion.StoreId);
        (await ListAsync("?status=Suspended")).Items.Single().Id.ShouldBe(tech.StoreId);
        (await ListAsync("?subscriptionState=Trial")).Items.Select(s => s.Id).ShouldBe(new[] { tech.StoreId, fashion.StoreId });
        (await ListAsync($"?planId={businessId}")).Items.Single().Id.ShouldBe(deco.StoreId);
        (await ListAsync("?sort=Subdomain")).Items.Select(s => s.Subdomain).ShouldBe(new[] { "deco", "fashion", "tech" });
        (await ListAsync("?sort=Subdomain&descending=true")).Items.Select(s => s.Subdomain).ShouldBe(new[] { "tech", "fashion", "deco" });

        var page2 = await ListAsync("?sort=Subdomain&pageSize=2&page=2");
        page2.ShouldSatisfyAllConditions(
            p => p.Total.ShouldBe(3),
            p => p.TotalPages.ShouldBe(2),
            p => p.Items.Single().Subdomain.ShouldBe("tech"));

        (await ListAsync($"?createdFrom={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(1).ToString("O"))}")).Total.ShouldBe(0);
    }

    [Test]
    public async Task The_details_show_the_owner_the_subscription_and_the_real_usage()
    {
        var shop = await MerchantAsync("fashion");
        await CreateProductAsync(shop.Token, "CH-01");
        await CreateProductAsync(shop.Token, "CH-02");

        var response = await SendAsync(HttpMethod.Get, $"{Path}/{shop.StoreId}", await AdminTokenAsync());

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var details = await ReadAsync<AdminStoreDetailsDto>(response);
        details.ShouldSatisfyAllConditions(
            d => d.Subdomain.ShouldBe("fashion"),
            d => d.Owner.ShouldNotBeNull().Email.ShouldBe("owner@fashion.tn"),
            d => d.SubscriptionState.ShouldBe(AdminSubscriptionState.Trial),
            d => d.Current.ShouldNotBeNull().IsTrial.ShouldBeTrue(),
            d => d.History.Count.ShouldBe(1),
            d => d.Usage.Products.ShouldBe(2),
            d => d.Usage.MaxProducts.ShouldBe(TrialPolicy.MaxProducts),
            d => d.Usage.Users.ShouldBe(1),
            d => d.Suspension.ShouldBeNull());

        (await SendAsync(HttpMethod.Get, $"{Path}/999999", await AdminTokenAsync())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_suspended_shop_is_closed_to_the_public_and_to_its_team_but_keeps_its_data()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");
        var admin = await AdminTokenAsync();

        var suspended = await SendAsync(HttpMethod.Post, $"{Path}/{shop.StoreId}/suspend", admin, new { reason = "Contenu non conforme" });
        suspended.StatusCode.ShouldBe(HttpStatusCode.OK, await suspended.Content.ReadAsStringAsync());
        var details = await ReadAsync<AdminStoreDetailsDto>(suspended);
        details.Status.ShouldBe(StoreStatus.Suspended);
        details.Suspension.ShouldNotBeNull().ShouldSatisfyAllConditions(
            s => s.Reason.ShouldBe("Contenu non conforme"),
            s => s.SuspendedBy.ShouldNotBeNull());

        // Public storefront: 503. Team: 403 with an explanation and a code, for reading and for writing.
        (await ShopAsync(HttpMethod.Get, "fashion", "/products")).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        var read = await SendAsync(HttpMethod.Get, "/api/v1/products", shop.Token);
        read.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ProblemCodeAsync(read)).ShouldBe(ShopAccessCodes.Suspended);
        // A response body can be read once: the explanation is checked on a second identical request.
        (await ProblemDetailAsync(await SendAsync(HttpMethod.Get, "/api/v1/products", shop.Token))).ShouldBe(ShopAccessCodes.SuspendedDetail);
        (await SendAsync(HttpMethod.Post, "/api/v1/products", shop.Token, new { name = "X", sku = "X-1", price = 10m, status = "Active" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, "/api/v1/subscriptions/current", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // The team can still sign in (to see the message); nothing was deleted.
        (await LoginAsync("owner@fashion.tn")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await using (var db = CreateContext(shop.StoreId))
        {
            (await db.Products.SingleAsync()).Id.ShouldBe(product.Id);
        }

        // The Super Admin's support access still works on a suspended shop (D19).
        var access = await SendAsync(HttpMethod.Post, $"{Path}/{shop.StoreId}/access", admin);
        var supportToken = (await ReadAsync<StoreAccessDto>(access)).AccessToken;
        (await SendAsync(HttpMethod.Get, "/api/v1/products", supportToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Reactivated: everything is back.
        var reactivated = await SendAsync(HttpMethod.Post, $"{Path}/{shop.StoreId}/activate", admin);
        reactivated.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<AdminStoreDetailsDto>(reactivated)).Suspension.ShouldBeNull();
        (await SendAsync(HttpMethod.Get, "/api/v1/products", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ShopAsync(HttpMethod.Get, "fashion", "/products")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var audit = CreateContext(storeId: null);
        var actions = await audit.AuditLogs.Where(a => a.StoreId == shop.StoreId && a.Action.StartsWith("Store."))
            .OrderBy(a => a.Id).Select(a => a.Action).ToListAsync();
        actions.ShouldBe(new[] { AuditActions.StoreCreated, AuditActions.StoreSuspended, AuditActions.StoreReactivated });
    }

    [Test]
    public async Task A_reactivated_shop_stays_closed_when_its_trial_is_over()
    {
        var shop = await MerchantAsync("fashion");
        var admin = await AdminTokenAsync();
        await SendAsync(HttpMethod.Post, $"{Path}/{shop.StoreId}/suspend", admin, new { reason = "Impayé" });

        Factory.Clock.Now = Factory.Clock.Now.AddDays(20);
        (await SendAsync(HttpMethod.Post, $"{Path}/{shop.StoreId}/activate", admin)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Suspension and subscription are separate (D40): reactivated, but the trial is over → closed / read-only.
        (await ShopAsync(HttpMethod.Get, "fashion", "/products")).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await CurrentAsync(shop.Token)).Access.ShouldBe(ShopAccess.ReadOnly);
    }

    [Test]
    public async Task Suspending_needs_a_reason_and_cannot_be_repeated()
    {
        var shop = await MerchantAsync("fashion");
        var admin = await AdminTokenAsync();

        var noReason = await SendAsync(HttpMethod.Post, $"{Path}/{shop.StoreId}/suspend", admin, new { reason = "" });
        noReason.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(noReason, "reason")).ShouldNotBeEmpty();

        (await SendAsync(HttpMethod.Post, $"{Path}/{shop.StoreId}/suspend", admin, new { reason = "Impayé" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Post, $"{Path}/{shop.StoreId}/suspend", admin, new { reason = "Impayé" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Post, $"{Path}/999999/suspend", admin, new { reason = "Impayé" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_shop_owner_or_staff_cannot_use_the_platform_administration()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var administrator = await StaffTokenAsync(fashion.StoreId, StoreRole.Administrator);

        foreach (var token in new[] { fashion.Token, administrator })
        {
            (await SendAsync(HttpMethod.Get, Path, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await SendAsync(HttpMethod.Get, $"{Path}/{deco.StoreId}", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await SendAsync(HttpMethod.Post, $"{Path}/{deco.StoreId}/suspend", token, new { reason = "x" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await SendAsync(HttpMethod.Get, "/api/v1/admin/subscriptions", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await SendAsync(HttpMethod.Get, Path, token: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var db = CreateContext(storeId: null);
        (await db.Stores.SingleAsync(s => s.Id == deco.StoreId)).Status.ShouldBe(StoreStatus.Active);
    }
}
