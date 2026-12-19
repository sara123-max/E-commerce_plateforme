using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Application.Features.Delivery;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Application.Features.ShoppingCart;
using CleanArchitecture.Application.Features.Storefront;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Checkout and order history (Phase 4, US-043..046, D8, D22, D24, D26): cash on delivery only, prices and stock
/// from the server, a copy of everything in the order, the stock kept aside for Pending orders, no double order.
/// </summary>
public class CheckoutApiTests : StorefrontApiTestBase
{
    private sealed record Customer(string Token, int AddressId);

    private static object DeliveryBody(
        string name, decimal fee, bool isActive = true, string[]? governorates = null, decimal? freeFrom = null) =>
        new
        {
            name,
            type = "HomeDelivery",
            carrier = "Mon propre service de livraison",
            fee,
            freeShippingThreshold = freeFrom,
            governorates = governorates ?? ["Tunis", "Ariana"],
            minDays = 2,
            maxDays = 4,
            isActive,
            sortOrder = 0,
        };

    /// <summary>A delivery method of the shop; by default it delivers to Tunis, where the test customers live.</summary>
    private async Task<DeliveryMethodDto> DeliveryAsync(
        string merchantToken,
        string name = "Standard",
        decimal fee = 7m,
        bool isActive = true,
        string[]? governorates = null,
        decimal? freeFrom = null)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/v1/delivery-methods", merchantToken,
            DeliveryBody(name, fee, isActive, governorates, freeFrom));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<DeliveryMethodDto>(response);
    }

    /// <summary>A signed-up customer of the shop with one delivery address.</summary>
    private async Task<Customer> CustomerAsync(string email, string subdomain = "fashion")
    {
        var (session, _) = await SignUpAsync(subdomain, email: email);
        var address = await ShopAsync(HttpMethod.Post, subdomain, "/account/addresses", new
        {
            fullName = "Sami Trabelsi", phone = "98123456", street = "12 rue de Marseille", city = "Tunis",
            governorate = "Tunis", postalCode = "1001",
        }, session.AccessToken);
        address.StatusCode.ShouldBe(HttpStatusCode.Created, await address.Content.ReadAsStringAsync());
        return new Customer(session.AccessToken, (await ReadAsync<CustomerAddressDto>(address)).Id);
    }

    private async Task AddToCartAsync(Customer customer, int productId, int quantity, int? variantId = null, string subdomain = "fashion")
    {
        var response = await ShopAsync(HttpMethod.Post, subdomain, "/cart/items", new { productId, variantId, quantity }, customer.Token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private Task<HttpResponseMessage> CheckoutAsync(
        Customer customer, int deliveryMethodId, Guid? key = null, int? addressId = null, string? note = null, string subdomain = "fashion") =>
        ShopAsync(HttpMethod.Post, subdomain, "/checkout", new
        {
            idempotencyKey = key ?? Guid.NewGuid(),
            addressId = addressId ?? customer.AddressId,
            deliveryMethodId,
            note,
        }, customer.Token);

    private async Task<OrderPlacedDto> PlaceAsync(Customer customer, int deliveryMethodId, Guid? key = null, string subdomain = "fashion")
    {
        var response = await CheckoutAsync(customer, deliveryMethodId, key, subdomain: subdomain);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<OrderPlacedDto>(response);
    }

    private async Task<CustomerOrderDto> OrderAsync(Customer customer, int number, string subdomain = "fashion")
    {
        var response = await ShopAsync(HttpMethod.Get, subdomain, $"/account/orders/{number}", token: customer.Token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<CustomerOrderDto>(response);
    }

    [Test]
    public async Task Checkout_places_a_pending_cash_on_delivery_order_and_empties_the_cart()
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token, fee: 7m);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", price: 50m, initialStock: 5);
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, 2);

        var response = await CheckoutAsync(customer, delivery.Id, note: "Sonnez deux fois");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var placed = await ReadAsync<OrderPlacedDto>(response);
        placed.ShouldSatisfyAllConditions(
            p => p.Number.ShouldBe(1001),
            p => p.Reference.ShouldBe("#1001"),
            p => p.Status.ShouldBe(OrderStatus.Pending),
            p => p.PaymentMethod.ShouldBe(PaymentMethod.CashOnDelivery),
            p => p.Total.ShouldBe(107m)); // 2 × 50 + 7 delivery

        var order = await OrderAsync(customer, placed.Number);
        order.ShouldSatisfyAllConditions(
            o => o.Items.Single().ShouldBe(new CustomerOrderItemDto(shirt.Id, "Chemise", null, 50m, 2, 100m, null)),
            o => o.Subtotal.ShouldBe(100m),
            o => o.Discount.ShouldBe(0m), // coupons: Phase 5 (D24)
            o => o.DeliveryFee.ShouldBe(7m),
            o => o.DeliveryMethodName.ShouldBe("Standard"),
            o => o.DeliveryEstimatedDelay.ShouldBe("2 à 4 jours"),
            o => o.PaymentStatus.ShouldBe(PaymentStatus.Pending),
            o => o.ShippingAddress.Street.ShouldBe("12 rue de Marseille"),
            o => o.ShippingAddress.Phone.ShouldBe("+21698123456"),
            o => o.Note.ShouldBe("Sonnez deux fois"),
            o => o.History.Single().Status.ShouldBe(OrderStatus.Pending));

        var cart = await ReadAsync<CartDto>(await ShopAsync(HttpMethod.Get, "fashion", "/cart", token: customer.Token));
        cart.Lines.ShouldBeEmpty();

        // D22: the stock itself is only decreased when the merchant confirms the order (Phase 5).
        await using var shop = CreateContext(fashion.StoreId);
        (await shop.Products.SingleAsync()).StockQuantity.ShouldBe(5);
    }

    [Test]
    public async Task The_same_checkout_sent_twice_gives_one_order()
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", initialStock: 5);
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, 1);
        var key = Guid.NewGuid();

        var first = await PlaceAsync(customer, delivery.Id, key);
        var second = await PlaceAsync(customer, delivery.Id, key); // double click: the cart is already empty

        second.Number.ShouldBe(first.Number);
        var orders = await ReadAsync<PagedResult<CustomerOrderSummaryDto>>(
            await ShopAsync(HttpMethod.Get, "fashion", "/account/orders", token: customer.Token));
        orders.Total.ShouldBe(1);
    }

    [Test]
    public async Task Units_in_pending_orders_are_not_available_to_other_customers()
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", initialStock: 3);
        var amina = await CustomerAsync("amina@mail.tn");
        var sami = await CustomerAsync("sami@mail.tn");

        await AddToCartAsync(amina, shirt.Id, 2);
        await PlaceAsync(amina, delivery.Id);

        // Stock 3, 2 kept for Amina's pending order: 1 left (D22).
        var page = await ReadAsync<PublicProductDto>(await ShopAsync(HttpMethod.Get, "fashion", $"/products/{shirt.Id}"));
        page.Available.ShouldBe(1);

        var tooMany = await ShopAsync(HttpMethod.Post, "fashion", "/cart/items", new { productId = shirt.Id, quantity = 2 }, sami.Token);
        tooMany.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(tooMany)).ShouldBe("Il ne reste que 1 unité(s) en stock.");

        await AddToCartAsync(sami, shirt.Id, 1);
        await PlaceAsync(sami, delivery.Id);

        var list = await ReadAsync<PagedResult<PublicProductListItemDto>>(await ShopAsync(HttpMethod.Get, "fashion", "/products"));
        list.Items.Single().InStock.ShouldBeFalse();
        (await ReadAsync<PagedResult<PublicProductListItemDto>>(await ShopAsync(HttpMethod.Get, "fashion", "/products?inStock=true")))
            .Items.ShouldBeEmpty();
    }

    [Test]
    public async Task Pending_units_are_counted_per_variant()
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token);
        var tshirt = await CreateProductAsync(fashion.Token, "TS-01", "T-shirt", price: 30m);
        var medium = await ReadAsync<VariantDto>(await SendAsync(HttpMethod.Post, $"/api/v1/products/{tshirt.Id}/variants", fashion.Token,
            new { size = "M", sku = "TS-01-M", price = 35m, initialStock = 2 }));
        await SendAsync(HttpMethod.Post, $"/api/v1/products/{tshirt.Id}/variants", fashion.Token, new { size = "L", sku = "TS-01-L", initialStock = 4 });
        var customer = await CustomerAsync("client@mail.tn");

        await AddToCartAsync(customer, tshirt.Id, 2, medium.Id);
        var placed = await PlaceAsync(customer, delivery.Id);

        (await OrderAsync(customer, placed.Number)).Items.Single().ShouldSatisfyAllConditions(
            i => i.VariantLabel.ShouldBe("M"),
            i => i.UnitPrice.ShouldBe(35m)); // the variant's own price

        var page = await ReadAsync<PublicProductDto>(await ShopAsync(HttpMethod.Get, "fashion", $"/products/{tshirt.Id}"));
        page.Variants.Select(v => (v.Label, v.Available)).ShouldBe(new[] { ("M", 0), ("L", 4) });
        page.Available.ShouldBe(4);
    }

    [Test]
    public async Task Checkout_is_refused_when_the_cart_is_empty_or_has_changed()
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", initialStock: 2);
        var amina = await CustomerAsync("amina@mail.tn");
        var sami = await CustomerAsync("sami@mail.tn");

        var empty = await CheckoutAsync(amina, delivery.Id);
        empty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(empty)).ShouldBe("Votre panier est vide.");

        // Both put the last 2 units in their cart; Sami orders first.
        await AddToCartAsync(amina, shirt.Id, 2);
        await AddToCartAsync(sami, shirt.Id, 2);
        await PlaceAsync(sami, delivery.Id);

        var changed = await CheckoutAsync(amina, delivery.Id);
        changed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(changed)).ShouldBe(PlaceOrderCommandHandler.CartChangedMessage);

        // Nothing was ordered and Amina's cart is kept, with the problem shown.
        var cart = await ReadAsync<CartDto>(await ShopAsync(HttpMethod.Get, "fashion", "/cart", token: amina.Token));
        cart.Lines.Single().Problem.ShouldBe("Ce produit est en rupture de stock.");
        (await ReadAsync<PagedResult<CustomerOrderSummaryDto>>(await ShopAsync(HttpMethod.Get, "fashion", "/account/orders", token: amina.Token)))
            .Total.ShouldBe(0);
    }

    [Test]
    public async Task The_address_and_the_delivery_method_must_be_the_customers_and_active()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var delivery = await DeliveryAsync(fashion.Token);
        var closed = await DeliveryAsync(fashion.Token, "Retrait", 0m, isActive: false);
        var decoDelivery = await DeliveryAsync(deco.Token, "Deco");
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", initialStock: 5);
        var amina = await CustomerAsync("amina@mail.tn");
        var sami = await CustomerAsync("sami@mail.tn");
        await AddToCartAsync(amina, shirt.Id, 1);

        var othersAddress = await CheckoutAsync(amina, delivery.Id, addressId: sami.AddressId);
        othersAddress.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(othersAddress, "addressId")).ShouldNotBeEmpty();

        foreach (var methodId in new[] { closed.Id, decoDelivery.Id, 999_999 })
        {
            var response = await CheckoutAsync(amina, methodId);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await FieldErrorsAsync(response, "deliveryMethodId")).ShouldNotBeEmpty();
        }
    }

    [Test]
    public async Task A_method_is_refused_when_it_does_not_deliver_to_the_addresss_governorate()
    {
        var fashion = await MerchantAsync("fashion");
        var sahel = await DeliveryAsync(fashion.Token, "Sahel", governorates: ["Sousse", "Monastir", "Mahdia"]);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", initialStock: 5);
        var customer = await CustomerAsync("client@mail.tn"); // lives in Tunis
        await AddToCartAsync(customer, shirt.Id, 1);

        var response = await CheckoutAsync(customer, sahel.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "deliveryMethodId")).ShouldContain(m => m.Contains("Tunis", StringComparison.Ordinal));
        (await ReadAsync<CartDto>(await ShopAsync(HttpMethod.Get, "fashion", "/cart", token: customer.Token)))
            .Lines.Count.ShouldBe(1);
    }

    [TestCase(2, 0, 100)] // 2 × 50 = 100: free delivery from 100
    [TestCase(1, 7, 57)] // 50 is below the threshold: 7 of delivery
    public async Task Delivery_is_free_from_the_methods_threshold(int quantity, decimal expectedFee, decimal expectedTotal)
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token, fee: 7m, freeFrom: 100m);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", price: 50m, initialStock: 5);
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, quantity);

        var placed = await PlaceAsync(customer, delivery.Id);

        placed.Total.ShouldBe(expectedTotal);
        (await OrderAsync(customer, placed.Number)).DeliveryFee.ShouldBe(expectedFee);
    }

    [Test]
    public async Task The_order_keeps_the_price_and_name_it_was_placed_with()
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token, fee: 7m);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", price: 50m, initialStock: 5);
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, 1);
        var placed = await PlaceAsync(customer, delivery.Id);

        (await SendAsync(HttpMethod.Put, $"/api/v1/products/{shirt.Id}", fashion.Token,
            new { name = "Chemise renommée", sku = "CH-01", price = 80m, lowStockThreshold = 5, status = "Active" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Put, $"/api/v1/delivery-methods/{delivery.Id}", fashion.Token,
            DeliveryBody("Standard", 12m)))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var order = await OrderAsync(customer, placed.Number);
        order.Items.Single().ShouldSatisfyAllConditions(i => i.ProductName.ShouldBe("Chemise"), i => i.UnitPrice.ShouldBe(50m));
        order.DeliveryFee.ShouldBe(7m);
        order.Total.ShouldBe(57m);
    }

    [Test]
    public async Task A_customer_sees_only_their_own_orders()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var delivery = await DeliveryAsync(fashion.Token);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", initialStock: 5);
        var amina = await CustomerAsync("amina@mail.tn");
        var sami = await CustomerAsync("sami@mail.tn");
        var aminaAtDeco = await CustomerAsync("amina@mail.tn", "deco");
        await AddToCartAsync(amina, shirt.Id, 1);
        var placed = await PlaceAsync(amina, delivery.Id);

        (await ReadAsync<PagedResult<CustomerOrderSummaryDto>>(await ShopAsync(HttpMethod.Get, "fashion", "/account/orders", token: sami.Token)))
            .Total.ShouldBe(0);
        (await ShopAsync(HttpMethod.Get, "fashion", $"/account/orders/{placed.Number}", token: sami.Token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        // The same person's account in another shop does not see it either.
        (await ShopAsync(HttpMethod.Get, "deco", $"/account/orders/{placed.Number}", token: aminaAtDeco.Token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var mine = await ReadAsync<PagedResult<CustomerOrderSummaryDto>>(
            await ShopAsync(HttpMethod.Get, "fashion", "/account/orders", token: amina.Token));
        mine.Items.Single().ShouldSatisfyAllConditions(o => o.Number.ShouldBe(1001), o => o.ItemCount.ShouldBe(1));
    }

    [Test]
    public async Task Each_shop_numbers_its_own_orders()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var fashionDelivery = await DeliveryAsync(fashion.Token);
        var decoDelivery = await DeliveryAsync(deco.Token);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", initialStock: 10);
        var vase = await CreateProductAsync(deco.Token, "VA-01", initialStock: 10);
        var amina = await CustomerAsync("amina@mail.tn");
        var aminaAtDeco = await CustomerAsync("amina@mail.tn", "deco");

        await AddToCartAsync(amina, shirt.Id, 1);
        (await PlaceAsync(amina, fashionDelivery.Id)).Number.ShouldBe(1001);
        await AddToCartAsync(amina, shirt.Id, 1);
        (await PlaceAsync(amina, fashionDelivery.Id)).Number.ShouldBe(1002);

        await AddToCartAsync(aminaAtDeco, vase.Id, 1, subdomain: "deco");
        (await PlaceAsync(aminaAtDeco, decoDelivery.Id, subdomain: "deco")).Number.ShouldBe(1001);
    }

    [Test]
    public async Task Only_a_signed_in_customer_of_the_shop_can_check_out()
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token);
        var body = new { idempotencyKey = Guid.NewGuid(), addressId = 1, deliveryMethodId = delivery.Id };

        (await ShopAsync(HttpMethod.Post, "fashion", "/checkout", body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ShopAsync(HttpMethod.Post, "fashion", "/checkout", body, fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
