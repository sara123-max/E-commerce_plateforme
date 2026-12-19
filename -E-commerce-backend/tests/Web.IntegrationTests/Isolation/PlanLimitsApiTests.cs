using System.Net;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Plan limits enforced by the backend (US-055, US-078, D37–D39): products and users, unlimited plans, simultaneous
/// creations, downgrade, and the read-only shop after the trial.
/// </summary>
public class PlanLimitsApiTests : SaasApiTestBase
{
    /// <summary>Adds products directly (fast), as if the merchant had created them.</summary>
    private static async Task AddProductsAsync(int storeId, int count, string prefix = "P")
    {
        await using var shop = CreateContext(storeId);
        for (var i = 0; i < count; i++)
        {
            shop.Products.Add(Product.Create($"Produit {i}", $"{prefix}-{i:0000}", 10m));
        }

        await shop.SaveChangesAsync();
    }

    private Task<HttpResponseMessage> CreateAsync(string token, string sku) =>
        SendAsync(HttpMethod.Post, "/api/v1/products", token, new { name = "Chemise", sku, price = 50m, status = "Active" });

    /// <summary>The plan-limit service of one shop, as the staff invitation feature will call it (D38).</summary>
    private async Task CanAddMemberAsync(int storeId)
    {
        using var scope = Factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().SetStore(storeId);
        await scope.ServiceProvider.GetRequiredService<PlanLimits>().EnsureCanAddMemberAsync(CancellationToken.None);
    }

    [Test]
    public async Task The_trial_allows_100_products()
    {
        var shop = await MerchantAsync("fashion");
        await AddProductsAsync(shop.StoreId, 99);

        (await CreateAsync(shop.Token, "CH-100")).StatusCode.ShouldBe(HttpStatusCode.Created);
        var refused = await CreateAsync(shop.Token, "CH-101");

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(refused)).ShouldNotBeNull().ShouldContain("100 produits");
    }

    [Test]
    public async Task Starter_allows_100_products_and_Business_1000()
    {
        var starter = await StarterAsync();
        var business = await BusinessAsync();
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        await PayAsync(fashion, starter);
        await PayAsync(deco, business);
        await AddProductsAsync(fashion.StoreId, 100);
        await AddProductsAsync(deco.StoreId, 999);

        (await CreateAsync(fashion.Token, "CH-X")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CreateAsync(deco.Token, "CH-X")).StatusCode.ShouldBe(HttpStatusCode.Created);
        var refused = await CreateAsync(deco.Token, "CH-Y");
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(refused)).ShouldNotBeNull().ShouldContain("1000 produits");
    }

    [Test]
    public async Task Enterprise_has_no_product_limit()
    {
        var shop = await MerchantAsync("fashion");
        await PayAsync(shop, await EnterpriseAsync());
        await AddProductsAsync(shop.StoreId, 1200);

        (await CreateAsync(shop.Token, "CH-X")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CurrentAsync(shop.Token)).Usage.ShouldSatisfyAllConditions(
            u => u.Products.ShouldBe(1201),
            u => u.MaxProducts.ShouldBeNull());
    }

    [Test]
    public async Task Simultaneous_creations_cannot_go_over_the_limit()
    {
        var shop = await MerchantAsync("fashion");
        await AddProductsAsync(shop.StoreId, 98); // 2 places left

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => CreateAsync(shop.Token, $"PAR-{i}")));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(2);
        responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).ShouldBe(3);
        await using var db = CreateContext(shop.StoreId);
        (await db.Products.CountAsync()).ShouldBe(100);
    }

    [Test]
    public async Task After_a_downgrade_nothing_is_deleted_but_no_product_can_be_added()
    {
        var shop = await MerchantAsync("fashion");
        await PayAsync(shop, await BusinessAsync());
        await AddProductsAsync(shop.StoreId, 150);

        await PayAsync(shop, await StarterAsync()); // another plan: replaces Business now (D41)

        (await CreateAsync(shop.Token, "CH-X")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Get, "/api/v1/products", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await CurrentAsync(shop.Token)).Usage.ShouldSatisfyAllConditions(
            u => u.Products.ShouldBe(150), // all kept
            u => u.MaxProducts.ShouldBe(100));
    }

    [Test]
    public async Task The_trial_and_Starter_allow_2_users_owner_included()
    {
        var shop = await MerchantAsync("fashion");

        await CanAddMemberAsync(shop.StoreId); // the Owner alone: 1 of 2

        await CreateStaffMemberAsync(shop.StoreId, "vendeur@mail.tn", StoreRole.ProductManager);
        var refused = await Should.ThrowAsync<DomainException>(() => CanAddMemberAsync(shop.StoreId));
        refused.Message.ShouldContain("2 utilisateurs");
    }

    [Test]
    public async Task Disabled_members_do_not_count_and_invited_ones_do()
    {
        var shop = await MerchantAsync("fashion");
        await CreateStaffMemberAsync(shop.StoreId, "vendeur@mail.tn", StoreRole.ProductManager);

        await using (var db = CreateContext(shop.StoreId))
        {
            (await db.StoreMembers.SingleAsync(m => m.Role == StoreRole.ProductManager)).Disable();
            await db.SaveChangesAsync();
        }

        await CanAddMemberAsync(shop.StoreId); // Owner + a disabled member: 1 of 2

        await using (var db = CreateContext(shop.StoreId))
        {
            var invitedUser = NewUser(Guid.NewGuid().ToString(), "invite@mail.tn", "invite@mail.tn", UserKind.Staff);
            await using (var platform = CreateContext(storeId: null))
            {
                platform.Users.Add(invitedUser);
                await platform.SaveChangesAsync();
            }

            db.StoreMembers.Add(StoreMember.Invite(invitedUser.Id, StoreRole.OrderManager, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        await Should.ThrowAsync<DomainException>(() => CanAddMemberAsync(shop.StoreId));
    }

    [Test]
    public async Task Business_allows_10_users_and_Enterprise_is_unlimited()
    {
        var business = await BusinessAsync();
        var enterprise = await EnterpriseAsync();
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        await PayAsync(fashion, business);
        await PayAsync(deco, enterprise);

        for (var i = 0; i < 9; i++)
        {
            await CreateStaffMemberAsync(fashion.StoreId, $"staff{i}@fashion.tn", StoreRole.OrderManager);
            await CreateStaffMemberAsync(deco.StoreId, $"staff{i}@deco.tn", StoreRole.OrderManager);
        }

        await Should.ThrowAsync<DomainException>(() => CanAddMemberAsync(fashion.StoreId)); // 10 of 10
        await CanAddMemberAsync(deco.StoreId);
        (await CurrentAsync(deco.Token)).Usage.ShouldSatisfyAllConditions(u => u.Users.ShouldBe(10), u => u.MaxUsers.ShouldBeNull());
    }

    [Test]
    public async Task After_the_trial_the_shop_is_read_only_until_a_plan_is_paid()
    {
        var plan = await StarterAsync();
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");
        var admin = await AdminTokenAsync(); // before moving the clock (tokens use the real time)

        Factory.Clock.Now = Factory.Clock.Now.AddDays(15); // trial over (US-078)

        // Reading works; changing is refused with a clear code; nothing was deleted.
        (await SendAsync(HttpMethod.Get, "/api/v1/products", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var refused = await CreateAsync(shop.Token, "CH-02");
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ProblemCodeAsync(refused)).ShouldBe(ShopAccessCodes.SubscriptionInactive);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/products/{product.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ShopAsync(HttpMethod.Get, "fashion", "/products")).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        await using (var db = CreateContext(shop.StoreId))
        {
            (await db.Products.CountAsync()).ShouldBe(1);
        }

        // The Owner can still choose a plan; once paid, everything works again.
        var request = await RequestPlanAsync(shop.Token, plan);
        request.StatusCode.ShouldBe(HttpStatusCode.OK, await request.Content.ReadAsStringAsync());
        var pending = (await ReadAsync<CurrentSubscriptionDto>(request)).Pending.ShouldNotBeNull();
        (await ConfirmAsync(pending.Id, admin)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await CreateAsync(shop.Token, "CH-02")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ShopAsync(HttpMethod.Get, "fashion", "/products")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
