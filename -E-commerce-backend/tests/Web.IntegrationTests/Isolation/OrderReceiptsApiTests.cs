using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// The order's "Bon de commande" PDF (Phase 5, D31): merchant (orders.invoice, current shop) and customer (own orders),
/// the data it shows, and that it is never presented as an invoice.
/// </summary>
public class OrderReceiptsApiTests : OrderApiTestBase
{
    private static async Task ShouldBePdfAsync(HttpResponseMessage response, int number)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        response.Content.Headers.ContentDisposition!.FileName!.Trim('"').ShouldBe($"bon-de-commande-{number}.pdf");

        var bytes = await response.Content.ReadAsByteArrayAsync();
        Encoding.ASCII.GetString(bytes, 0, 5).ShouldBe("%PDF-");
        bytes.Length.ShouldBeGreaterThan(1000);
    }

    /// <summary>The data the PDF is drawn from, built in a scope of the given shop.</summary>
    private async Task<OrderReceipt> ReceiptDataAsync(int storeId, int number)
    {
        using var scope = Factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().SetStore(storeId);
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        return (await scope.ServiceProvider.GetRequiredService<OrderReceiptBuilder>().BuildAsync(context.Orders, number, CancellationToken.None))
            .ShouldNotBeNull();
    }

    [Test]
    public async Task The_merchant_downloads_the_receipt_of_an_order_as_a_pdf()
    {
        var (shop, _, _, order) = await OrderedAsync(quantity: 2, price: 50m);

        await ShouldBePdfAsync(await SendAsync(HttpMethod.Get, $"/api/v1/orders/{order.Number}/receipt", shop.Token), order.Number);
    }

    [Test]
    public async Task The_receipt_shows_the_order_as_placed_and_says_it_is_not_an_invoice()
    {
        var (shop, productId, _, order) = await OrderedAsync(quantity: 2, price: 50m);
        // The catalogue changes afterwards: the receipt keeps the order's own copies.
        (await SendAsync(HttpMethod.Put, $"/api/v1/products/{productId}", shop.Token,
                new { name = "Chemise renommée", sku = "CH-01", price = 80m, lowStockThreshold = 5, status = "Active" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var receipt = await ReceiptDataAsync(shop.StoreId, order.Number);

        receipt.ShouldSatisfyAllConditions(
            r => r.Reference.ShouldBe("#1001"),
            r => r.StatusLabel.ShouldBe("En attente"),
            r => r.CustomerName.ShouldBe("Sami Trabelsi"),
            r => r.ShippingCity.ShouldBe("Tunis"),
            r => r.Lines.Single().ShouldSatisfyAllConditions(
                l => l.ProductName.ShouldBe("Chemise"),
                l => l.UnitPrice.ShouldBe(50m),
                l => l.Quantity.ShouldBe(2),
                l => l.LineTotal.ShouldBe(100m)),
            r => r.Subtotal.ShouldBe(100m),
            r => r.DeliveryFee.ShouldBe(7m),
            r => r.Total.ShouldBe(107m),
            r => r.PaymentMethodLabel.ShouldBe("Paiement à la livraison"),
            r => r.PaymentStatusLabel.ShouldBe("À payer à la livraison"),
            r => r.PlacedAt.Offset.ShouldBe(TimeSpan.FromHours(1))); // shop time (Africa/Tunis)
        OrderReceipt.NotAnInvoiceNotice.ShouldContain("ne constitue pas une facture");

        // Delivered: the cash was collected.
        await MoveAsync(shop.Token, order.Number, "Pending", "Confirmed");
        await MoveAsync(shop.Token, order.Number, "Confirmed", "Preparing");
        await MoveAsync(shop.Token, order.Number, "Preparing", "Shipped");
        await MoveAsync(shop.Token, order.Number, "Shipped", "Delivered");
        (await ReceiptDataAsync(shop.StoreId, order.Number)).ShouldSatisfyAllConditions(
            r => r.StatusLabel.ShouldBe("Livrée"),
            r => r.PaymentStatusLabel.ShouldBe("Payée"));
    }

    [TestCase(StoreRole.Administrator, HttpStatusCode.OK)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.OK)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.ProductManager, HttpStatusCode.Forbidden)]
    public async Task Only_roles_with_the_invoice_permission_download_the_receipt(StoreRole role, HttpStatusCode expected)
    {
        var (shop, _, _, order) = await OrderedAsync();
        var token = await StaffTokenAsync(shop.StoreId, role);

        (await SendAsync(HttpMethod.Get, $"/api/v1/orders/{order.Number}/receipt", token)).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task Another_shop_cannot_download_the_receipt()
    {
        var (fashion, _, _, order) = await OrderedAsync();
        var deco = await MerchantAsync("deco");

        (await SendAsync(HttpMethod.Get, $"/api/v1/orders/{order.Number}/receipt", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"/api/v1/orders/{order.Number}/receipt?storeId={fashion.StoreId}", deco.Token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, "/api/v1/orders/9999/receipt", fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_customer_downloads_the_receipt_of_their_own_orders_only()
    {
        var (shop, productId, owner, order) = await OrderedAsync();

        await ShouldBePdfAsync(
            await ShopAsync(HttpMethod.Get, "fashion", $"/account/orders/{order.Number}/receipt", token: owner.Token), order.Number);

        // Another customer of the same shop: not found.
        var other = await CustomerAsync("autre@mail.tn");
        (await ShopAsync(HttpMethod.Get, "fashion", $"/account/orders/{order.Number}/receipt", token: other.Token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Not signed in: refused.
        (await ShopAsync(HttpMethod.Get, "fashion", $"/account/orders/{order.Number}/receipt"))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // The customer's token on another shop's address: refused by the tenant resolution.
        await MerchantAsync("deco");
        (await ShopAsync(HttpMethod.Get, "deco", $"/account/orders/{order.Number}/receipt", token: owner.Token))
            .StatusCode.ShouldBeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_long_order_is_drawn_over_several_pages()
    {
        var renderer = Factory.Services.GetRequiredService<IOrderReceiptRenderer>();
        var lines = Enumerable.Range(1, 80)
            .Select(i => new OrderReceiptLine($"Article {i} — édition spéciale", i % 2 == 0 ? "Taille M / Rouge" : null, $"SKU-{i:000}", i, 12.5m, 12.5m * i))
            .ToList();
        var now = new DateTimeOffset(2026, 12, 19, 10, 30, 0, TimeSpan.FromHours(1));

        var pdf = renderer.Render(new OrderReceipt(
            "Fashion Store", "12 avenue Habib Bourguiba, Tunis", "71 000 000", "contact@fashion.tn",
            "#1001", now, "Confirmée", "Leïla Ben Salah", "leila@mail.tn", "+21698123456",
            "Leïla Ben Salah", "98123456", "5 rue de l'Église", "Sfax", "Sfax", "3000",
            "Livraison express", "1 à 2 jours", lines,
            lines.Sum(l => l.LineTotal), 10m, "BIENVENUE", 0m, lines.Sum(l => l.LineTotal) - 10m,
            "Paiement à la livraison", "À payer à la livraison", "Merci d'appeler avant de livrer.", now));

        Encoding.ASCII.GetString(pdf, 0, 5).ShouldBe("%PDF-");
        // 80 lines do not fit on one A4 page: the table continues on the next pages (with its header repeated).
        Regex.Count(Encoding.Latin1.GetString(pdf), @"/Type\s*/Page\b(?!s)").ShouldBeGreaterThan(1);
    }
}
