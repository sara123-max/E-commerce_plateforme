using System.Net;
using System.Net.Http.Headers;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Storefront;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Public storefront (Phase 4, US-040..042, D25): the shop of the address, its active products only.</summary>
public class StorefrontApiTests : CatalogueApiTestBase
{
    /// <summary>A visitor's request on a shop's own address ("fashion.localhost").</summary>
    private async Task<HttpResponseMessage> VisitAsync(string subdomain, string path, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/storefront{path}");
        request.Headers.Host = $"{subdomain}.localhost";
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await Client.SendAsync(request);
    }

    private async Task<PagedResult<PublicProductListItemDto>> CatalogueAsync(string subdomain, string query = "")
    {
        var response = await VisitAsync(subdomain, $"/products{query}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<PagedResult<PublicProductListItemDto>>(response);
    }

    [Test]
    public async Task Each_address_shows_its_own_shop_and_only_its_active_products()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        await CreateProductAsync(fashion.Token, "CH-01", "Chemise en lin", initialStock: 4);
        await CreateProductAsync(fashion.Token, "CH-02", "Chemise cachée", status: "Inactive");
        await CreateProductAsync(deco.Token, "VA-01", "Vase en terre");

        var info = await ReadAsync<StorefrontInfoDto>(await VisitAsync("fashion", ""));
        info.Subdomain.ShouldBe("fashion");
        info.Currency.ShouldBe("TND");

        (await CatalogueAsync("fashion")).Items.Select(p => p.Name).ShouldBe(new[] { "Chemise en lin" });
        (await CatalogueAsync("deco")).Items.Select(p => p.Name).ShouldBe(new[] { "Vase en terre" });
    }

    [Test]
    public async Task The_product_page_shows_variants_and_stock_but_never_the_cost_price()
    {
        var fashion = await MerchantAsync("fashion");
        var product = await CreateProductAsync(fashion.Token, "TS-01", "T-shirt", price: 30m, costPrice: 12m);
        await SendAsync(HttpMethod.Post, $"/api/v1/products/{product.Id}/variants", fashion.Token,
            new { size = "M", sku = "TS-01-M", initialStock = 3 });
        await SendAsync(HttpMethod.Post, $"/api/v1/products/{product.Id}/variants", fashion.Token,
            new { size = "L", sku = "TS-01-L", price = 32m, initialStock = 0 });

        var response = await VisitAsync("fashion", $"/products/{product.Id}");

        var json = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, json);
        json.ShouldNotContain("costPrice", Case.Insensitive);
        json.ShouldNotContain("TS-01", Case.Insensitive); // no internal references either
        var page = await ReadAsync<PublicProductDto>(response);
        page.Available.ShouldBe(3);
        page.Variants.Select(v => (v.Label, v.Price, v.Available)).ShouldBe(new[] { ("M", 30m, 3), ("L", 32m, 0) });
    }

    [Test]
    public async Task Inactive_products_and_other_shops_products_are_not_found()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var hidden = await CreateProductAsync(fashion.Token, "CH-02", status: "Inactive");
        var vase = await CreateProductAsync(deco.Token, "VA-01", "Vase en terre");

        (await VisitAsync("fashion", $"/products/{hidden.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        // Changing the id in the address cannot reach another shop's product.
        (await VisitAsync("fashion", $"/products/{vase.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await VisitAsync("deco", $"/products/{vase.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_catalogue_can_be_searched_filtered_sorted_and_paginated()
    {
        var fashion = await MerchantAsync("fashion");
        var women = await CreateCategoryAsync(fashion.Token, "Femme");
        var dresses = await CreateCategoryAsync(fashion.Token, "Robes", women.Id);
        await CreateProductAsync(fashion.Token, "RB-01", "Robe longue", price: 120m, categoryId: dresses.Id, initialStock: 2);
        await CreateProductAsync(fashion.Token, "RB-02", "Robe courte", price: 80m, categoryId: dresses.Id);
        await CreateProductAsync(fashion.Token, "CH-01", "Chemise", price: 60m, initialStock: 5);
        await SendAsync(HttpMethod.Put, $"/api/v1/products/{(await CreateProductAsync(fashion.Token, "PR-01", "Pull promo", price: 100m)).Id}",
            fashion.Token, new { name = "Pull promo", sku = "PR-01", price = 100m, promoPrice = 50m, lowStockThreshold = 5, status = "Active" });

        (await CatalogueAsync("fashion", "?search=ROBE")).Items.Select(p => p.Name).ShouldBe(new[] { "Robe courte", "Robe longue" }, ignoreOrder: true);
        (await CatalogueAsync("fashion", $"?categoryId={women.Id}")).Total.ShouldBe(2); // sub-categories included
        (await CatalogueAsync("fashion", "?minPrice=55&maxPrice=90")).Items.Select(p => p.Name)
            .ShouldBe(new[] { "Robe courte", "Chemise" }, ignoreOrder: true); // the pullover is paid 50 (promotion): outside
        (await CatalogueAsync("fashion", "?onSale=true")).Items.Single().Name.ShouldBe("Pull promo");
        (await CatalogueAsync("fashion", "?inStock=true")).Items.Select(p => p.Name).ShouldBe(new[] { "Chemise", "Robe longue" }, ignoreOrder: true);
        (await CatalogueAsync("fashion", "?sort=PriceAsc")).Items.Select(p => p.Name)
            .ShouldBe(new[] { "Pull promo", "Chemise", "Robe courte", "Robe longue" });

        var firstPage = await CatalogueAsync("fashion", "?pageSize=3&sort=Name");
        firstPage.ShouldSatisfyAllConditions(p => p.Total.ShouldBe(4), p => p.TotalPages.ShouldBe(2), p => p.Items.Count.ShouldBe(3));
    }

    [Test]
    public async Task Wrong_filters_are_refused_per_field()
    {
        await MerchantAsync("fashion");

        var response = await VisitAsync("fashion", "/products?minPrice=100&maxPrice=10");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "maxPrice")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Categories_are_the_shops_own_with_their_products_on_sale()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var shirts = await CreateCategoryAsync(fashion.Token, "Chemises");
        await CreateCategoryAsync(deco.Token, "Vases");
        await CreateProductAsync(fashion.Token, "CH-01", categoryId: shirts.Id);
        await CreateProductAsync(fashion.Token, "CH-02", categoryId: shirts.Id, status: "Inactive");

        var categories = await ReadAsync<List<PublicCategoryDto>>(await VisitAsync("fashion", "/categories"));

        categories.Single().ShouldSatisfyAllConditions(c => c.Name.ShouldBe("Chemises"), c => c.ProductCount.ShouldBe(1));
    }

    [Test]
    public async Task An_unknown_shop_or_the_platform_address_is_not_found()
    {
        await MerchantAsync("fashion");

        (await VisitAsync("inconnue", "")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        // The platform address (no shop subdomain) has no storefront, even with a merchant's token.
        var merchant = await MerchantAsync("deco");
        (await GetWithTokenAsync("/api/v1/storefront/products", merchant.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_suspended_shop_or_a_shop_whose_trial_is_over_is_unavailable()
    {
        await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        await using (var platform = CreateContext(storeId: null))
        {
            (await platform.Stores.SingleAsync(s => s.Id == deco.StoreId)).Suspend("Impayé", "admin-1", DateTimeOffset.UtcNow);
            await platform.SaveChangesAsync();
        }

        var suspended = await VisitAsync("deco", "/products");
        suspended.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await ReadAsync<ProblemDetails>(suspended)).Detail.ShouldBe("Cette boutique est momentanément indisponible.");

        (await VisitAsync("fashion", "/products")).StatusCode.ShouldBe(HttpStatusCode.OK);
        Factory.Clock.Now = DateTimeOffset.UtcNow.AddDays(15); // 14-day trial over, no plan paid (D25)
        (await VisitAsync("fashion", "/products")).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }
}
