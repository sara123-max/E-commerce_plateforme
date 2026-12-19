using System.Net;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Application.Features.Delivery;
using CleanArchitecture.Application.Features.Orders;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Helpers for the merchant order tests (Phase 5): a delivery method, customers, carts and placed orders.</summary>
public abstract class OrderApiTestBase : StorefrontApiTestBase
{
    protected sealed record ShopCustomer(string Token, int AddressId);

    /// <summary>A delivery method that delivers to Tunis (where the test customers live).</summary>
    protected async Task<DeliveryMethodDto> DeliveryAsync(string merchantToken, decimal fee = 7m)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/v1/delivery-methods", merchantToken, new
        {
            name = "Standard",
            type = "HomeDelivery",
            carrier = "Mon propre service de livraison",
            fee,
            governorates = new[] { "Tunis", "Ariana" },
            minDays = 2,
            maxDays = 4,
            isActive = true,
            sortOrder = 0,
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<DeliveryMethodDto>(response);
    }

    /// <summary>A signed-up customer of the shop (by email, or by phone) with one delivery address in Tunis.</summary>
    protected async Task<ShopCustomer> CustomerAsync(
        string? email, string subdomain = "fashion", string fullName = "Sami Trabelsi", string? phone = null)
    {
        var (session, _) = await SignUpAsync(subdomain, email: email, phone: phone);
        var address = await ShopAsync(HttpMethod.Post, subdomain, "/account/addresses", new
        {
            fullName, phone = "98123456", street = "12 rue de Marseille", city = "Tunis", governorate = "Tunis", postalCode = "1001",
        }, session.AccessToken);
        address.StatusCode.ShouldBe(HttpStatusCode.Created, await address.Content.ReadAsStringAsync());
        return new ShopCustomer(session.AccessToken, (await ReadAsync<CustomerAddressDto>(address)).Id);
    }

    protected async Task AddToCartAsync(ShopCustomer customer, int productId, int quantity, int? variantId = null, string subdomain = "fashion")
    {
        var response = await ShopAsync(HttpMethod.Post, subdomain, "/cart/items", new { productId, variantId, quantity }, customer.Token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    protected async Task<OrderPlacedDto> PlaceAsync(ShopCustomer customer, int deliveryMethodId, string subdomain = "fashion", string? note = null)
    {
        var response = await ShopAsync(HttpMethod.Post, subdomain, "/checkout", new
        {
            idempotencyKey = Guid.NewGuid(),
            addressId = customer.AddressId,
            deliveryMethodId,
            note,
        }, customer.Token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<OrderPlacedDto>(response);
    }

    /// <summary>A shop with a delivery method, one product in stock and one customer who ordered it.</summary>
    protected async Task<(Merchant Shop, int ProductId, ShopCustomer Customer, OrderPlacedDto Order)> OrderedAsync(
        int stock = 5, int quantity = 2, decimal price = 50m, string subdomain = "fashion")
    {
        var shop = await MerchantAsync(subdomain);
        var delivery = await DeliveryAsync(shop.Token);
        var product = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: price, initialStock: stock);
        var customer = await CustomerAsync($"client@{subdomain}.tn", subdomain);
        await AddToCartAsync(customer, product.Id, quantity, subdomain: subdomain);
        var order = await PlaceAsync(customer, delivery.Id, subdomain);
        return (shop, product.Id, customer, order);
    }

    protected Task<HttpResponseMessage> ChangeStatusAsync(
        string token, int number, string from, string to, string? note = null, bool? restock = null) =>
        SendAsync(HttpMethod.Post, $"/api/v1/orders/{number}/status", token, new { from, to, note, restock });

    protected async Task<OrderStatusChangedDto> MoveAsync(string token, int number, string from, string to, bool? restock = null)
    {
        var response = await ChangeStatusAsync(token, number, from, to, restock: restock);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<OrderStatusChangedDto>(response);
    }

    protected async Task<MerchantOrderDto> MerchantOrderAsync(string token, int number)
    {
        var response = await SendAsync(HttpMethod.Get, $"/api/v1/orders/{number}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<MerchantOrderDto>(response);
    }

    /// <summary>The stock of a product (or variant), read straight from the database.</summary>
    protected static async Task<int> StockAsync(int storeId, int productId, int? variantId = null)
    {
        await using var context = CreateContext(storeId);
        return variantId is { } id
            ? await context.ProductVariants.Where(v => v.Id == id).Select(v => v.StockQuantity).SingleAsync()
            : await context.Products.Where(p => p.Id == productId).Select(p => p.StockQuantity).SingleAsync();
    }
}
