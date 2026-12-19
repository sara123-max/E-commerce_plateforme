using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Coupons;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Promo codes (Phase 5, US-038/039, D34): the merchant's coupons, the customer's check, and the order that applies
/// and counts the code on the server (free delivery compared after the discount).
/// </summary>
public class CouponsApiTests : OrderApiTestBase
{
    private const string Path = "/api/v1/coupons";

    private async Task<CouponDto> CreateCouponAsync(string token, object body)
    {
        var response = await SendAsync(HttpMethod.Post, Path, token, body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<CouponDto>(response);
    }

    private static object Coupon(
        string code = "ete2026", string type = "Percentage", decimal value = 10m, string? startsOn = null,
        string? endsOn = null, int? maxUses = null, bool isActive = true) =>
        new { code, type, value, startsOn, endsOn, maxUses, isActive };

    private Task<HttpResponseMessage> CheckoutAsync(ShopCustomer customer, int deliveryMethodId, string? couponCode, Guid? key = null) =>
        ShopAsync(HttpMethod.Post, "fashion", "/checkout", new
        {
            idempotencyKey = key ?? Guid.NewGuid(),
            addressId = customer.AddressId,
            deliveryMethodId,
            couponCode,
        }, customer.Token);

    /// <summary>A shop day (Tunis), as "yyyy-MM-dd", relative to the test clock's today.</summary>
    private string Day(int offset) =>
        DateOnly.FromDateTime(Factory.Clock.Now.ToOffset(TimeSpan.FromHours(1)).DateTime).AddDays(offset).ToString("yyyy-MM-dd");

    // ─── Merchant ────────────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task The_merchant_creates_lists_updates_and_deletes_coupons()
    {
        var shop = await MerchantAsync("fashion");

        var ete = await CreateCouponAsync(shop.Token, Coupon(code: " ete 2026 ", value: 15m, maxUses: 100));
        ete.ShouldSatisfyAllConditions(
            c => c.Code.ShouldBe("ETE2026"),
            c => c.State.ShouldBe(CouponState.Active),
            c => c.UsedCount.ShouldBe(0));
        var later = await CreateCouponAsync(shop.Token, Coupon(code: "NOEL", type: "FixedAmount", value: 20m, startsOn: Day(5)));
        later.State.ShouldBe(CouponState.Scheduled);
        var old = await CreateCouponAsync(shop.Token, Coupon(code: "PASSE", endsOn: Day(-1)));
        old.State.ShouldBe(CouponState.Expired);

        // Same code again (any case): refused on the code field.
        var duplicate = await SendAsync(HttpMethod.Post, Path, shop.Token, Coupon(code: "Ete2026"));
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync<Microsoft.AspNetCore.Http.HttpValidationProblemDetails>(duplicate)).Errors.ShouldContainKey("code");
        (await SendAsync(HttpMethod.Post, Path, shop.Token, Coupon(code: "TROP", value: 150m))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Post, Path, shop.Token, Coupon(code: "DATES", startsOn: Day(3), endsOn: Day(1))))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var list = await ReadAsync<PagedResult<CouponDto>>(await SendAsync(HttpMethod.Get, Path, shop.Token));
        list.Items.Select(c => c.Code).ShouldBe(new[] { "PASSE", "NOEL", "ETE2026" });
        (await ReadAsync<PagedResult<CouponDto>>(await SendAsync(HttpMethod.Get, $"{Path}?search=et", shop.Token)))
            .Items.Single().Code.ShouldBe("ETE2026");

        var updated = await SendAsync(HttpMethod.Put, $"{Path}/{ete.Id}", shop.Token, Coupon(code: "ETE2026", value: 20m, isActive: false));
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await ReadAsync<CouponDto>(updated)).ShouldSatisfyAllConditions(
            c => c.Value.ShouldBe(20m),
            c => c.State.ShouldBe(CouponState.Inactive));

        (await SendAsync(HttpMethod.Delete, $"{Path}/{later.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync<PagedResult<CouponDto>>(await SendAsync(HttpMethod.Get, Path, shop.Token))).Total.ShouldBe(2);
    }

    [Test]
    public async Task Another_shop_has_its_own_codes_and_cannot_touch_these()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var ete = await CreateCouponAsync(fashion.Token, Coupon());

        // The same code is allowed in another shop.
        await CreateCouponAsync(deco.Token, Coupon());

        (await SendAsync(HttpMethod.Put, $"{Path}/{ete.Id}", deco.Token, Coupon(value: 50m))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{Path}/{ete.Id}", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync<PagedResult<CouponDto>>(await SendAsync(HttpMethod.Get, Path, deco.Token))).Items.Single().Value.ShouldBe(10m);
        (await ReadAsync<PagedResult<CouponDto>>(await SendAsync(HttpMethod.Get, Path, fashion.Token))).Items.Single().Id.ShouldBe(ete.Id);
    }

    [TestCase(StoreRole.Administrator, HttpStatusCode.OK)]
    [TestCase(StoreRole.ProductManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.Forbidden)]
    public async Task Only_owner_and_administrator_manage_coupons(StoreRole role, HttpStatusCode expected)
    {
        var shop = await MerchantAsync("fashion");
        var token = await StaffTokenAsync(shop.StoreId, role);

        (await SendAsync(HttpMethod.Get, Path, token)).StatusCode.ShouldBe(expected);
        (await SendAsync(HttpMethod.Post, Path, token, Coupon())).StatusCode
            .ShouldBe(expected == HttpStatusCode.OK ? HttpStatusCode.Created : expected);
    }

    // ─── Customer ────────────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task A_valid_code_lowers_the_order_and_is_counted_once()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token, fee: 7m);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 10);
        var coupon = await CreateCouponAsync(shop.Token, Coupon(value: 15m, maxUses: 10));
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, 2);

        // The customer checks the code on the checkout page (any case).
        var check = await ShopAsync(HttpMethod.Post, "fashion", "/checkout/coupon", new { code = "ete2026" }, customer.Token);
        check.StatusCode.ShouldBe(HttpStatusCode.OK, await check.Content.ReadAsStringAsync());
        (await ReadAsync<CouponPreviewDto>(check)).ShouldSatisfyAllConditions(
            p => p.Code.ShouldBe("ETE2026"),
            p => p.Subtotal.ShouldBe(100m),
            p => p.Discount.ShouldBe(15m));

        var key = Guid.NewGuid();
        var placed = await CheckoutAsync(customer, delivery.Id, " Ete2026 ", key);
        placed.StatusCode.ShouldBe(HttpStatusCode.OK, await placed.Content.ReadAsStringAsync());
        var order = await ReadAsync<OrderPlacedDto>(placed);
        order.Total.ShouldBe(92m); // 100 − 15 + 7

        // Sent again (double click): the same order, the code counted once.
        (await CheckoutAsync(customer, delivery.Id, "ETE2026", key)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var details = await MerchantOrderAsync(shop.Token, order.Number);
        details.ShouldSatisfyAllConditions(
            d => d.Subtotal.ShouldBe(100m),
            d => d.Discount.ShouldBe(15m),
            d => d.CouponCode.ShouldBe("ETE2026"),
            d => d.Total.ShouldBe(92m));
        (await ReadAsync<PagedResult<CouponDto>>(await SendAsync(HttpMethod.Get, Path, shop.Token)))
            .Items.Single(c => c.Id == coupon.Id).UsedCount.ShouldBe(1);

        // A used coupon cannot be deleted; cancelling the order does not give the use back.
        (await SendAsync(HttpMethod.Delete, $"{Path}/{coupon.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await MoveAsync(shop.Token, order.Number, "Pending", "Cancelled");
        (await ReadAsync<PagedResult<CouponDto>>(await SendAsync(HttpMethod.Get, Path, shop.Token)))
            .Items.Single().UsedCount.ShouldBe(1);
    }

    [Test]
    public async Task Free_delivery_is_decided_after_the_discount()
    {
        var shop = await MerchantAsync("fashion");
        var response = await SendAsync(HttpMethod.Post, "/api/v1/delivery-methods", shop.Token, new
        {
            name = "Standard", type = "HomeDelivery", carrier = "Mon propre service de livraison", fee = 7m,
            freeShippingThreshold = 100m, governorates = new[] { "Tunis" }, minDays = 2, maxDays = 4, isActive = true, sortOrder = 0,
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var deliveryId = (await ReadAsync<Application.Features.Delivery.DeliveryMethodDto>(response)).Id;
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 55m, initialStock: 10);
        await CreateCouponAsync(shop.Token, Coupon(code: "MOINS20", type: "FixedAmount", value: 20m));
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, 2); // 110: free delivery without the coupon

        var placed = await CheckoutAsync(customer, deliveryId, "MOINS20");

        placed.StatusCode.ShouldBe(HttpStatusCode.OK, await placed.Content.ReadAsStringAsync());
        (await ReadAsync<OrderPlacedDto>(placed)).Total.ShouldBe(97m); // 110 − 20 = 90 < 100 → + 7
    }

    [Test]
    public async Task An_unusable_code_says_why_and_places_nothing()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 10);
        await CreateCouponAsync(shop.Token, Coupon(code: "PASSE", endsOn: Day(-1)));
        await CreateCouponAsync(shop.Token, Coupon(code: "BIENTOT", startsOn: Day(3)));
        await CreateCouponAsync(shop.Token, Coupon(code: "ARRETE", isActive: false));
        await CreateCouponAsync(shop.Token, Coupon(code: "UNEFOIS", maxUses: 1));
        var first = await CustomerAsync("premier@mail.tn");
        var second = await CustomerAsync("second@mail.tn");
        await AddToCartAsync(first, shirt.Id, 1);
        await AddToCartAsync(second, shirt.Id, 1);

        // Another shop's code does not exist here.
        var deco = await MerchantAsync("deco");
        await CreateCouponAsync(deco.Token, Coupon(code: "DECO10"));

        async Task<string> Refusal(string code)
        {
            var response = await CheckoutAsync(second, delivery.Id, code);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            var problem = await ReadAsync<Microsoft.AspNetCore.Http.HttpValidationProblemDetails>(response);
            return problem.Errors["couponCode"].Single();
        }

        (await Refusal("INCONNU")).ShouldBe("Ce code promo n'existe pas.");
        (await Refusal("DECO10")).ShouldBe("Ce code promo n'existe pas.");
        (await Refusal("PASSE")).ShouldBe("Ce code promo a expiré.");
        (await Refusal("BIENTOT")).ShouldStartWith("Ce code promo sera valable à partir du");
        (await Refusal("ARRETE")).ShouldBe("Ce code promo n'est plus valable.");

        // One use left: the first customer takes it, the second is refused.
        (await CheckoutAsync(first, delivery.Id, "UNEFOIS")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Refusal("UNEFOIS")).ShouldContain("nombre maximal");
        var check = await ShopAsync(HttpMethod.Post, "fashion", "/checkout/coupon", new { code = "UNEFOIS" }, second.Token);
        check.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Nothing was placed for the second customer, and their cart is still there.
        await using var db = CreateContext(shop.StoreId);
        (await db.Orders.CountAsync()).ShouldBe(1);
        (await db.CartItems.CountAsync()).ShouldBe(1);
    }
}
