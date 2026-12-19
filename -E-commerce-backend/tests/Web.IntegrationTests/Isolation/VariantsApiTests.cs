using System.Net;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Product variants (US-019): options, own SKU, own stock, product stock = sum of variants.</summary>
public class VariantsApiTests : CatalogueApiTestBase
{
    private static string Variants(int productId) => $"/api/v1/products/{productId}/variants";

    [Test]
    public async Task Variants_have_their_own_stock_and_the_product_stock_is_their_sum()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "TS-01", "T-shirt", price: 30m);

        var m = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "M", color = "Rouge", sku = "TS-01-M-R", initialStock = 4 });
        var l = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "L", color = "Rouge", sku = "TS-01-L-R", price = 32m, initialStock = 6 });

        m.StatusCode.ShouldBe(HttpStatusCode.Created, await m.Content.ReadAsStringAsync());
        l.StatusCode.ShouldBe(HttpStatusCode.Created, await l.Content.ReadAsStringAsync());
        (await ReadAsync<VariantDto>(m)).ShouldSatisfyAllConditions(
            v => v.Label.ShouldBe("M / Rouge"),
            v => v.EffectivePrice.ShouldBe(30m),
            v => v.StockQuantity.ShouldBe(4),
            v => v.StockLevel.ShouldBe(StockLevel.Low)); // 4 ≤ threshold 5
        (await ReadAsync<VariantDto>(l)).EffectivePrice.ShouldBe(32m);

        var details = await ReadAsync<ProductDetailsDto>(await GetWithTokenAsync($"/api/v1/products/{product.Id}", shop.Token));
        details.StockQuantity.ShouldBe(10);
        details.Variants.Count.ShouldBe(2);

        await using var db = CreateContext(shop.StoreId);
        (await db.StockMovements.Where(x => x.VariantId != null).SumAsync(x => x.Quantity)).ShouldBe(10);
    }

    [Test]
    public async Task Invalid_or_duplicate_variants_are_refused()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "TS-01");
        await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "M", color = "Rouge", sku = "TS-01-M", initialStock = 0 });

        var noOption = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { sku = "TS-01-X", initialStock = 0 });
        var sameOptions = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = " m ", color = "ROUGE", sku = "TS-01-M2", initialStock = 0 });
        var productSku = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "L", sku = "ts-01", initialStock = 0 });
        var badPrice = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "XL", sku = "TS-01-XL", price = 0m, initialStock = 0 });

        (await FieldErrorsAsync(noOption, "options")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(sameOptions, "options")).ShouldContain("Une variante avec ces options existe déjà pour ce produit.");
        (await FieldErrorsAsync(productSku, "sku")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(badPrice, "price")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task The_first_variant_takes_over_the_stock_the_product_already_had()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "TS-01", initialStock: 8);

        var first = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "M", color = "Bleu", sku = "TS-01-M", initialStock = 0 });
        var second = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "L", color = "Bleu", sku = "TS-01-L", initialStock = 2 });

        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        (await ReadAsync<VariantDto>(first)).StockQuantity.ShouldBe(8);
        (await ReadAsync<VariantDto>(second)).StockQuantity.ShouldBe(2); // later variants: their own stock only

        var details = await ReadAsync<ProductDetailsDto>(await GetWithTokenAsync($"/api/v1/products/{product.Id}", shop.Token));
        details.StockQuantity.ShouldBe(10); // 8 taken over + 2 new: nothing lost, nothing counted twice

        // The history says where the 8 units went.
        await using var db = CreateContext(shop.StoreId);
        var transfer = await db.StockMovements.SingleAsync(m => m.Reason == "Stock du produit attribué à sa première variante");
        transfer.ShouldSatisfyAllConditions(
            m => m.VariantLabel.ShouldBe("M / Bleu"),
            m => m.Type.ShouldBe(StockMovementType.Adjustment),
            m => m.Quantity.ShouldBe(8),
            m => m.StockAfter.ShouldBe(8));
    }

    [Test]
    public async Task Stock_taken_over_and_initial_stock_add_up_on_the_first_variant()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "TS-01", initialStock: 3);

        var first = await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "M", sku = "TS-01-M", initialStock = 4 });

        (await ReadAsync<VariantDto>(first)).StockQuantity.ShouldBe(7);
        (await ReadAsync<ProductDetailsDto>(await GetWithTokenAsync($"/api/v1/products/{product.Id}", shop.Token)))
            .StockQuantity.ShouldBe(7);
    }

    [Test]
    public async Task A_variant_is_updated_and_deleted_only_without_stock()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "TS-01");
        var withStock = await ReadAsync<VariantDto>(await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "M", sku = "TS-01-M", initialStock = 2 }));
        var empty = await ReadAsync<VariantDto>(await SendAsync(HttpMethod.Post, Variants(product.Id), shop.Token, new { size = "L", sku = "TS-01-L", initialStock = 0 }));

        var update = await SendAsync(HttpMethod.Put, $"{Variants(product.Id)}/{empty.Id}", shop.Token, new { size = "L", color = "Bleu", sku = "TS-01-L-B", price = 35m });
        update.StatusCode.ShouldBe(HttpStatusCode.OK, await update.Content.ReadAsStringAsync());
        (await ReadAsync<VariantDto>(update)).Label.ShouldBe("L / Bleu");

        (await SendAsync(HttpMethod.Delete, $"{Variants(product.Id)}/{withStock.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Delete, $"{Variants(product.Id)}/{empty.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var left = await ReadAsync<List<VariantDto>>(await GetWithTokenAsync(Variants(product.Id), shop.Token));
        left.Select(v => v.Id).ShouldBe(new[] { withStock.Id });
    }

    [Test]
    public async Task A_shop_cannot_touch_another_shops_variants()
    {
        var shopA = await MerchantAsync("boutique-a");
        var shopB = await MerchantAsync("boutique-b");
        var productA = await CreateProductAsync(shopA.Token, "A-01");
        var variantA = await ReadAsync<VariantDto>(await SendAsync(HttpMethod.Post, Variants(productA.Id), shopA.Token, new { size = "M", sku = "A-01-M", initialStock = 1 }));

        (await GetWithTokenAsync(Variants(productA.Id), shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, Variants(productA.Id), shopB.Token, new { size = "S", sku = "B-S", initialStock = 0 }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{Variants(productA.Id)}/{variantA.Id}", shopB.Token, new { size = "X", sku = "B-X" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{Variants(productA.Id)}/{variantA.Id}", shopB.Token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await ReadAsync<List<VariantDto>>(await GetWithTokenAsync(Variants(productA.Id), shopA.Token))).Single().Sku.ShouldBe("A-01-M");
    }
}
