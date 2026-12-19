using System.Net;
using CleanArchitecture.Application.Features.Delivery;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Http;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Delivery methods (Phase 4, US-073, D23): managed by the Owner / Admin, shown on the storefront when active.</summary>
public class DeliveryMethodsApiTests : StorefrontApiTestBase
{
    private const string Path = "/api/v1/delivery-methods";

    private static readonly string[] GrandTunis = ["Tunis", "Ariana", "Ben Arous", "La Manouba"];

    private static object Method(
        string name,
        decimal fee,
        bool isActive = true,
        int sortOrder = 0,
        int? minDays = 2,
        int? maxDays = 4,
        string[]? governorates = null,
        decimal? freeFrom = null,
        string type = "HomeDelivery",
        string carrier = "Mon propre service de livraison") =>
        new
        {
            name,
            description = (string?)null,
            type,
            carrier,
            fee,
            freeShippingThreshold = freeFrom,
            governorates = governorates ?? GrandTunis,
            minDays,
            maxDays,
            isActive,
            sortOrder,
        };

    private async Task<DeliveryMethodDto> CreateAsync(string token, object method)
    {
        var response = await SendAsync(HttpMethod.Post, Path, token, method);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<DeliveryMethodDto>(response);
    }

    [Test]
    public async Task The_owner_creates_lists_updates_and_deletes_delivery_methods()
    {
        var fashion = await MerchantAsync("fashion");

        var express = await CreateAsync(fashion.Token, Method("Express", 12.5m, sortOrder: 2, minDays: 1, maxDays: 1, type: "Express", carrier: "Aramex"));
        var standard = await CreateAsync(fashion.Token, Method("Standard", 7m, sortOrder: 1));

        var list = await ReadAsync<List<DeliveryMethodDto>>(await SendAsync(HttpMethod.Get, Path, fashion.Token));
        list.Select(d => d.Name).ShouldBe(new[] { "Standard", "Express" });
        list[0].EstimatedDelay.ShouldBe("2 à 4 jours");
        list[1].EstimatedDelay.ShouldBe("1 jour");
        list[1].Type.ShouldBe(DeliveryType.Express);
        list[1].Carrier.ShouldBe("Aramex");

        var updated = await SendAsync(HttpMethod.Put, $"{Path}/{express.Id}", fashion.Token, Method("Express", 15m, sortOrder: 2));
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await ReadAsync<DeliveryMethodDto>(updated)).Fee.ShouldBe(15m);

        (await SendAsync(HttpMethod.Delete, $"{Path}/{standard.Id}", fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync<List<DeliveryMethodDto>>(await SendAsync(HttpMethod.Get, Path, fashion.Token)))
            .Select(d => d.Name).ShouldBe(new[] { "Express" });
    }

    [Test]
    public async Task Wrong_values_and_duplicate_names_are_refused_per_field()
    {
        var fashion = await MerchantAsync("fashion");
        await CreateAsync(fashion.Token, Method("Standard", 7m));

        var invalid = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method("", -1m));
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync<HttpValidationProblemDetails>(invalid)).Errors.Keys.ShouldBe(new[] { "name", "fee" }, ignoreOrder: true);

        var millimes = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method("Express", 7.1234m));
        millimes.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(millimes, "fee")).ShouldNotBeEmpty();

        var duplicate = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method(" standard ", 5m));
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(duplicate, "name")).ShouldNotBeEmpty();
    }

    [TestCase(StoreRole.Administrator, HttpStatusCode.OK)]
    [TestCase(StoreRole.ProductManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.Forbidden)]
    public async Task Only_the_owner_and_administrators_manage_delivery(StoreRole role, HttpStatusCode expected)
    {
        var fashion = await MerchantAsync("fashion");
        var token = await StaffTokenAsync(fashion.StoreId, role);

        (await SendAsync(HttpMethod.Get, Path, token)).StatusCode.ShouldBe(expected);
        var create = await SendAsync(HttpMethod.Post, Path, token, Method("Standard", 7m));
        create.StatusCode.ShouldBe(expected == HttpStatusCode.OK ? HttpStatusCode.Created : expected);
    }

    [Test]
    public async Task A_shop_cannot_see_or_change_another_shops_delivery_methods()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var fashionMethod = await CreateAsync(fashion.Token, Method("Standard", 7m));

        (await ReadAsync<List<DeliveryMethodDto>>(await SendAsync(HttpMethod.Get, Path, deco.Token))).ShouldBeEmpty();
        (await SendAsync(HttpMethod.Put, $"{Path}/{fashionMethod.Id}", deco.Token, Method("Volé", 0m)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{Path}/{fashionMethod.Id}", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        // Deco can use the same name in its own shop.
        await CreateAsync(deco.Token, Method("Standard", 5m));
    }

    [Test]
    public async Task Zones_threshold_and_delay_are_checked_per_field()
    {
        var fashion = await MerchantAsync("fashion");

        var noZone = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method("Standard", 7m, governorates: []));
        noZone.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(noZone, "governorates")).ShouldNotBeEmpty();

        var unknown = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method("Standard", 7m, governorates: ["Paris"]));
        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(unknown, "governorates")).ShouldNotBeEmpty();

        var threshold = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method("Standard", 7m, freeFrom: 0m));
        threshold.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(threshold, "freeShippingThreshold")).ShouldNotBeEmpty();

        var reversed = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method("Standard", 7m, minDays: 5, maxDays: 2));
        reversed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(reversed, "maxDays")).ShouldNotBeEmpty();

        var half = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method("Standard", 7m, minDays: 2, maxDays: null));
        half.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(half, "maxDays")).ShouldNotBeEmpty();

        var noCarrier = await SendAsync(HttpMethod.Post, Path, fashion.Token, Method("Standard", 7m, carrier: " "));
        noCarrier.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(noCarrier, "carrier")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Governorates_are_stored_with_their_official_spelling_once_and_in_order()
    {
        var fashion = await MerchantAsync("fashion");

        var method = await CreateAsync(fashion.Token,
            Method("Sahel", 9m, governorates: ["sousse", "Mahdia", "MONASTIR", "Sousse"], minDays: null, maxDays: null, freeFrom: 150m));

        method.Governorates.ShouldBe(new[] { "Mahdia", "Monastir", "Sousse" });
        method.FreeShippingThreshold.ShouldBe(150m);
        method.EstimatedDelay.ShouldBeNull();
    }

    [Test]
    public async Task The_storefront_shows_only_the_shops_active_methods()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        await CreateAsync(fashion.Token, Method("Express", 12m, sortOrder: 2));
        await CreateAsync(fashion.Token, Method("Standard", 7m, sortOrder: 1));
        await CreateAsync(fashion.Token, Method("Retrait en boutique", 0m, isActive: false));
        await CreateAsync(deco.Token, Method("Livraison deco", 5m));

        var response = await ShopAsync(HttpMethod.Get, "fashion", "/delivery-methods");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var methods = await ReadAsync<List<PublicDeliveryMethodDto>>(response);
        methods.Select(d => (d.Name, d.Fee)).ShouldBe(new[] { ("Standard", 7m), ("Express", 12m) });
        methods[0].Governorates.ShouldBe(new[] { "Ariana", "Ben Arous", "La Manouba", "Tunis" });
        methods[0].EstimatedDelay.ShouldBe("2 à 4 jours");
    }
}
