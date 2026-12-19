using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Products (US-015..017) through the API, on PostgreSQL.</summary>
public class ProductsApiTests : CatalogueApiTestBase
{
    private const string Path = "/api/v1/products";

    [Test]
    public async Task A_product_is_created_with_its_initial_stock_recorded()
    {
        var shop = await MerchantAsync("fashion");
        var category = await CreateCategoryAsync(shop.Token, "Chemises");

        var response = await SendAsync(HttpMethod.Post, Path, shop.Token, new
        {
            name = "Chemise en lin",
            sku = " ch-lin-01 ",
            shortDescription = "Lin lavé",
            description = "Chemise en lin lavé, coupe droite.",
            price = 89.900m,
            promoPrice = 69.500m,
            costPrice = 35m,
            initialStock = 12,
            lowStockThreshold = 3,
            categoryId = category.Id,
            status = "Active",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var product = await ReadAsync<ProductDetailsDto>(response);
        product.ShouldSatisfyAllConditions(
            p => p.Sku.ShouldBe("CH-LIN-01"),
            p => p.Price.ShouldBe(89.900m),
            p => p.PromoPrice.ShouldBe(69.500m),
            p => p.CostPrice.ShouldBe(35m),
            p => p.StockQuantity.ShouldBe(12),
            p => p.StockLevel.ShouldBe(StockLevel.InStock),
            p => p.CategoryName.ShouldBe("Chemises"));

        await using var db = CreateContext(shop.StoreId);
        var movement = await db.StockMovements.SingleAsync();
        movement.ShouldSatisfyAllConditions(
            m => m.ProductId.ShouldBe(product.Id),
            m => m.Type.ShouldBe(StockMovementType.In),
            m => m.Quantity.ShouldBe(12),
            m => m.StockAfter.ShouldBe(12),
            m => m.Reason.ShouldBe("Stock initial"));
    }

    [Test]
    public async Task Invalid_data_is_reported_per_field()
    {
        var shop = await MerchantAsync("fashion");

        var response = await SendAsync(HttpMethod.Post, Path, shop.Token, new
        {
            name = "",
            sku = "CH 01",
            price = 0m,
            promoPrice = 10m,
            costPrice = -1m,
            initialStock = -5,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        // A response body can be read only once: read it, then check every field.
        var problem = await ReadAsync<HttpValidationProblemDetails>(response);
        foreach (var field in new[] { "name", "sku", "price", "costPrice", "initialStock" })
        {
            problem.Errors.ShouldContainKey(field);
        }
    }

    [Test]
    public async Task The_promo_price_cannot_exceed_the_price()
    {
        var shop = await MerchantAsync("fashion");

        var response = await SendAsync(HttpMethod.Post, Path, shop.Token, new { name = "Chemise", sku = "CH-1", price = 50m, promoPrice = 60m, initialStock = 0 });

        (await FieldErrorsAsync(response, "promoPrice")).ShouldContain("Le prix promotionnel ne peut pas dépasser le prix.");
    }

    [Test]
    public async Task A_sku_is_unique_in_a_shop_but_not_across_shops()
    {
        var shopA = await MerchantAsync("boutique-a");
        var shopB = await MerchantAsync("boutique-b");
        await CreateProductAsync(shopA.Token, "CH-01");

        var duplicate = await SendAsync(HttpMethod.Post, Path, shopA.Token, new { name = "Autre", sku = "ch-01", price = 10m, initialStock = 0 });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(duplicate, "sku")).ShouldContain("Cette référence (SKU) est déjà utilisée dans votre boutique.");

        await CreateProductAsync(shopB.Token, "CH-01"); // another shop: allowed
    }

    [Test]
    public async Task The_list_is_paginated()
    {
        var shop = await MerchantAsync("fashion");
        await using (var db = CreateContext(shop.StoreId))
        {
            for (var i = 1; i <= 25; i++)
            {
                db.Products.Add(Product.Create($"Produit {i:00}", $"P-{i:00}", 10m));
            }

            await db.SaveChangesAsync();
        }

        var page = await ReadAsync<PagedResult<ProductListItemDto>>(
            await GetWithTokenAsync($"{Path}?page=2&pageSize=10&sort=Name", shop.Token));

        page.ShouldSatisfyAllConditions(
            p => p.Total.ShouldBe(25),
            p => p.TotalPages.ShouldBe(3),
            p => p.Page.ShouldBe(2),
            p => p.Items.Count.ShouldBe(10),
            p => p.Items[0].Name.ShouldBe("Produit 11"));
    }

    [Test]
    public async Task Products_can_be_searched_and_filtered()
    {
        var shop = await MerchantAsync("fashion");
        var clothes = await CreateCategoryAsync(shop.Token, "Vêtements");
        var shirts = await CreateCategoryAsync(shop.Token, "Chemises", clothes.Id);
        await CreateProductAsync(shop.Token, "CH-LIN", "Chemise en lin", initialStock: 20, categoryId: shirts.Id);
        await CreateProductAsync(shop.Token, "PA-JEAN", "Pantalon jean", initialStock: 2, categoryId: clothes.Id);
        await CreateProductAsync(shop.Token, "CA-CUIR", "Casquette cuir", initialStock: 0, status: "Inactive");

        async Task<string[]> Names(string query) =>
            [.. (await ReadAsync<PagedResult<ProductListItemDto>>(await GetWithTokenAsync($"{Path}?{query}", shop.Token)))
                .Items.Select(p => p.Name).Order()];

        (await Names("search=LIN")).ShouldBe(new[] { "Chemise en lin" });
        (await Names("search=pa-jean")).ShouldBe(new[] { "Pantalon jean" });
        (await Names($"categoryId={clothes.Id}")).ShouldBe(new[] { "Chemise en lin", "Pantalon jean" }); // with sub-categories
        (await Names($"categoryId={shirts.Id}")).ShouldBe(new[] { "Chemise en lin" });
        (await Names("status=Inactive")).ShouldBe(new[] { "Casquette cuir" });
        (await Names("stock=Low")).ShouldBe(new[] { "Pantalon jean" });
        (await Names("stock=OutOfStock")).ShouldBe(new[] { "Casquette cuir" });
        (await Names("stock=InStock")).ShouldBe(new[] { "Chemise en lin" });
    }

    [Test]
    public async Task An_update_changes_the_product_but_never_its_stock()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", initialStock: 7);

        var response = await SendAsync(HttpMethod.Put, $"{Path}/{product.Id}", shop.Token, new
        {
            name = "Chemise en lin bio",
            sku = "CH-01-BIO",
            price = 99m,
            lowStockThreshold = 2,
            status = "Inactive",
            stockQuantity = 500, // not part of the request: ignored
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var updated = await ReadAsync<ProductDetailsDto>(response);
        updated.ShouldSatisfyAllConditions(
            p => p.Name.ShouldBe("Chemise en lin bio"),
            p => p.Sku.ShouldBe("CH-01-BIO"),
            p => p.Price.ShouldBe(99m),
            p => p.Status.ShouldBe(ProductStatus.Inactive),
            p => p.StockQuantity.ShouldBe(7));
    }

    [Test]
    public async Task A_deleted_product_is_gone_with_its_stock_history()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", initialStock: 3);

        (await SendAsync(HttpMethod.Delete, $"{Path}/{product.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await GetWithTokenAsync($"{Path}/{product.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var db = CreateContext(shop.StoreId);
        (await db.StockMovements.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_cost_price_is_hidden_from_roles_that_do_not_edit_products()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01", costPrice: 35m);
        var orderManager = await StaffTokenAsync(shop.StoreId, StoreRole.OrderManager);
        var productManager = await StaffTokenAsync(shop.StoreId, StoreRole.ProductManager);

        (await ReadAsync<ProductDetailsDto>(await GetWithTokenAsync($"{Path}/{product.Id}", orderManager))).CostPrice.ShouldBeNull();
        (await ReadAsync<ProductDetailsDto>(await GetWithTokenAsync($"{Path}/{product.Id}", productManager))).CostPrice.ShouldBe(35m);
        (await SendAsync(HttpMethod.Post, Path, orderManager, new { name = "X", sku = "X-1", price = 1m, initialStock = 0 }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_shop_can_neither_see_nor_change_another_shops_products()
    {
        var shopA = await MerchantAsync("boutique-a");
        var shopB = await MerchantAsync("boutique-b");
        var categoryA = await CreateCategoryAsync(shopA.Token, "Catégorie A");
        var productA = await CreateProductAsync(shopA.Token, "A-01", initialStock: 4, categoryId: categoryA.Id);

        (await ReadAsync<PagedResult<ProductListItemDto>>(await GetWithTokenAsync(Path, shopB.Token))).Total.ShouldBe(0);
        (await GetWithTokenAsync($"{Path}/{productA.Id}", shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{Path}/{productA.Id}", shopB.Token, new { name = "Piraté", sku = "A-01", price = 1m, lowStockThreshold = 0, status = "Active" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{Path}/{productA.Id}", shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Shop A's category cannot be used by shop B.
        var withForeignCategory = await SendAsync(HttpMethod.Post, Path, shopB.Token, new { name = "B", sku = "B-01", price = 1m, initialStock = 0, categoryId = categoryA.Id });
        (await FieldErrorsAsync(withForeignCategory, "categoryId")).ShouldContain("Cette catégorie est introuvable.");

        var stillThere = await ReadAsync<ProductDetailsDto>(await GetWithTokenAsync($"{Path}/{productA.Id}", shopA.Token));
        stillThere.Name.ShouldBe("Chemise en lin");
        stillThere.StockQuantity.ShouldBe(4);
    }

    [Test]
    public async Task The_trial_product_limit_is_enforced()
    {
        var shop = await MerchantAsync("fashion");
        await using (var db = CreateContext(shop.StoreId))
        {
            for (var i = 1; i <= TrialPolicy.MaxProducts; i++)
            {
                db.Products.Add(Product.Create($"Produit {i}", $"P-{i}", 10m));
            }

            await db.SaveChangesAsync();
        }

        var response = await SendAsync(HttpMethod.Post, Path, shop.Token, new { name = "Un de trop", sku = "P-TOO-MANY", price = 10m, initialStock = 0 });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(response))!.ShouldContain($"{TrialPolicy.MaxProducts} produits");
    }
}
