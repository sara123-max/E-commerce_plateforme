using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Application.Features.Catalogue.Stock;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Stock movements and alerts (spec module 9, US-017, US-035) on PostgreSQL.</summary>
public class StockApiTests : CatalogueApiTestBase
{
    private static string Movements(int productId) => $"/api/v1/products/{productId}/stock-movements";

    private Task<HttpResponseMessage> RecordAsync(string token, int productId, object body) =>
        SendAsync(HttpMethod.Post, Movements(productId), token, body);

    private async Task<int> StockOfAsync(string token, int productId) =>
        (await ReadAsync<ProductDetailsDto>(await GetWithTokenAsync($"/api/v1/products/{productId}", token))).StockQuantity;

    [Test]
    public async Task A_restocking_increases_the_stock_and_appears_in_the_history()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", initialStock: 5);

        var response = await RecordAsync(shop.Token, product.Id, new { type = "In", quantity = 20, reference = "BL-2026-118" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await ReadAsync<StockMovementDto>(response)).ShouldSatisfyAllConditions(
            m => m.Quantity.ShouldBe(20),
            m => m.StockAfter.ShouldBe(25),
            m => m.Reference.ShouldBe("BL-2026-118"),
            m => m.CreatedByName.ShouldBe("Amina Ben Ali"));
        (await StockOfAsync(shop.Token, product.Id)).ShouldBe(25);

        var history = await ReadAsync<PagedResult<StockMovementDto>>(await GetWithTokenAsync(Movements(product.Id), shop.Token));
        history.Items.Select(m => (m.Type, m.Quantity, m.StockAfter)).ShouldBe(new[]
        {
            (StockMovementType.In, 20, 25),
            (StockMovementType.In, 5, 5), // initial stock
        });
    }

    [Test]
    public async Task An_exit_decreases_the_stock_but_never_below_zero()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", initialStock: 3);

        var exit = await RecordAsync(shop.Token, product.Id, new { type = "Out", quantity = 2, reason = "Casse" });
        var tooMuch = await RecordAsync(shop.Token, product.Id, new { type = "Out", quantity = 5, reason = "Perte" });

        exit.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ReadAsync<StockMovementDto>(exit)).Quantity.ShouldBe(-2);
        tooMuch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(tooMuch)).ShouldBe("Stock insuffisant : il reste 1 unité(s).");

        (await StockOfAsync(shop.Token, product.Id)).ShouldBe(1);
        await using var db = CreateContext(shop.StoreId);
        (await db.StockMovements.CountAsync()).ShouldBe(2); // the refused exit left no trace
    }

    [Test]
    public async Task Invalid_movements_are_refused_per_field()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", initialStock: 3);

        var noReason = await RecordAsync(shop.Token, product.Id, new { type = "Out", quantity = 1 });
        var zero = await RecordAsync(shop.Token, product.Id, new { type = "In", quantity = 0 });
        var negative = await RecordAsync(shop.Token, product.Id, new { type = "In", quantity = -4 });

        (await FieldErrorsAsync(noReason, "reason")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(zero, "quantity")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(negative, "quantity")).ShouldNotBeEmpty();
        (await StockOfAsync(shop.Token, product.Id)).ShouldBe(3);
    }

    [Test]
    public async Task An_adjustment_sets_the_counted_stock_and_records_the_difference()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", initialStock: 12);

        var up = await RecordAsync(shop.Token, product.Id, new { type = "Adjustment", quantity = 17, reason = "Inventaire" });
        var down = await RecordAsync(shop.Token, product.Id, new { type = "Adjustment", quantity = 0, reason = "Inventaire" });
        var same = await RecordAsync(shop.Token, product.Id, new { type = "Adjustment", quantity = 0, reason = "Inventaire" });

        (await ReadAsync<StockMovementDto>(up)).ShouldSatisfyAllConditions(m => m.Quantity.ShouldBe(5), m => m.StockAfter.ShouldBe(17));
        (await ReadAsync<StockMovementDto>(down)).ShouldSatisfyAllConditions(m => m.Quantity.ShouldBe(-17), m => m.StockAfter.ShouldBe(0));
        same.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await StockOfAsync(shop.Token, product.Id)).ShouldBe(0);
    }

    [Test]
    public async Task With_variants_the_movement_targets_one_variant_and_the_product_total_follows()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "TS-01");
        var m = await ReadAsync<VariantDto>(await SendAsync(HttpMethod.Post, $"/api/v1/products/{product.Id}/variants", shop.Token, new { size = "M", color = "Rouge", sku = "TS-01-M", initialStock = 2 }));
        await SendAsync(HttpMethod.Post, $"/api/v1/products/{product.Id}/variants", shop.Token, new { size = "L", sku = "TS-01-L", initialStock = 3 });

        var withoutVariant = await RecordAsync(shop.Token, product.Id, new { type = "In", quantity = 5 });
        var onVariant = await RecordAsync(shop.Token, product.Id, new { type = "In", quantity = 5, variantId = m.Id });

        withoutVariant.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync<StockMovementDto>(onVariant)).ShouldSatisfyAllConditions(
            x => x.VariantLabel.ShouldBe("M / Rouge"),
            x => x.StockAfter.ShouldBe(7)); // the variant's stock
        (await StockOfAsync(shop.Token, product.Id)).ShouldBe(10); // 7 + 3

        var mHistory = await ReadAsync<PagedResult<StockMovementDto>>(await GetWithTokenAsync($"{Movements(product.Id)}?variantId={m.Id}", shop.Token));
        mHistory.Total.ShouldBe(2);
    }

    [Test]
    public async Task Two_simultaneous_exits_cannot_oversell()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", initialStock: 4);

        var results = await Task.WhenAll(
            RecordAsync(shop.Token, product.Id, new { type = "Out", quantity = 3, reason = "Vente boutique physique" }),
            RecordAsync(shop.Token, product.Id, new { type = "Out", quantity = 3, reason = "Vente boutique physique" }));

        results.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        results.Count(r => r.StatusCode == HttpStatusCode.BadRequest).ShouldBe(1);
        (await StockOfAsync(shop.Token, product.Id)).ShouldBe(1);
    }

    [Test]
    public async Task Alerts_list_low_and_empty_products_and_variants()
    {
        var shop = await MerchantAsync("fashion");
        await CreateProductAsync(shop.Token, "OK-01", "Bien fourni", initialStock: 50);
        await CreateProductAsync(shop.Token, "LOW-01", "Presque vide", initialStock: 2);
        await CreateProductAsync(shop.Token, "OUT-01", "Épuisé", initialStock: 0);
        var tshirt = await CreateProductAsync(shop.Token, "TS-01", "T-shirt");
        await SendAsync(HttpMethod.Post, $"/api/v1/products/{tshirt.Id}/variants", shop.Token, new { size = "M", sku = "TS-01-M", initialStock = 40 });
        await SendAsync(HttpMethod.Post, $"/api/v1/products/{tshirt.Id}/variants", shop.Token, new { size = "L", sku = "TS-01-L", initialStock = 0 });

        var alerts = await ReadAsync<PagedResult<StockAlertDto>>(await GetWithTokenAsync("/api/v1/stock/alerts", shop.Token));
        alerts.Items.Select(a => (a.Sku, a.Level)).ShouldBe(new[]
        {
            ("OUT-01", StockLevel.OutOfStock),
            ("TS-01-L", StockLevel.OutOfStock), // one size is out even though the T-shirt total is 40
            ("LOW-01", StockLevel.Low),
        }, ignoreOrder: true);

        var summary = await ReadAsync<StockSummaryDto>(await GetWithTokenAsync("/api/v1/stock/summary", shop.Token));
        summary.ShouldBe(new StockSummaryDto(LowCount: 1, OutOfStockCount: 2));

        var onlyLow = await ReadAsync<PagedResult<StockAlertDto>>(await GetWithTokenAsync("/api/v1/stock/alerts?level=Low", shop.Token));
        onlyLow.Items.Single().Sku.ShouldBe("LOW-01");
    }

    [TestCase(StoreRole.ProductManager, HttpStatusCode.Created)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.Forbidden)]
    public async Task Only_inventory_roles_record_movements_but_every_role_reads_the_history(StoreRole role, HttpStatusCode expected)
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", initialStock: 1);
        var token = await StaffTokenAsync(shop.StoreId, role);

        (await GetWithTokenAsync(Movements(product.Id), token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RecordAsync(token, product.Id, new { type = "In", quantity = 1 })).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task A_shop_can_neither_read_nor_move_another_shops_stock()
    {
        var shopA = await MerchantAsync("boutique-a");
        var shopB = await MerchantAsync("boutique-b");
        var productA = await CreateProductAsync(shopA.Token, "A-01", initialStock: 0);

        (await GetWithTokenAsync(Movements(productA.Id), shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RecordAsync(shopB.Token, productA.Id, new { type = "In", quantity = 100 })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync<PagedResult<StockAlertDto>>(await GetWithTokenAsync("/api/v1/stock/alerts", shopB.Token))).Total.ShouldBe(0);

        (await StockOfAsync(shopA.Token, productA.Id)).ShouldBe(0);
    }
}
