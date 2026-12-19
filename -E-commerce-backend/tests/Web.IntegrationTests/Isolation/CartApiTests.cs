using System.Net;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Application.Features.ShoppingCart;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// The customer's server cart (Phase 4, D26): today's prices and stock from the catalogue, one cart per
/// customer, only products of the shop of the address, and the browser cart merged at login.
/// </summary>
public class CartApiTests : StorefrontApiTestBase
{
    private Task<HttpResponseMessage> AddAsync(string token, int productId, int quantity = 1, int? variantId = null, string subdomain = "fashion") =>
        ShopAsync(HttpMethod.Post, subdomain, "/cart/items", new { productId, variantId, quantity }, token);

    private async Task<CartDto> CartAsync(string token, string subdomain = "fashion")
    {
        var response = await ShopAsync(HttpMethod.Get, subdomain, "/cart", token: token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<CartDto>(response);
    }

    private async Task<CartDto> AddOkAsync(string token, int productId, int quantity = 1, int? variantId = null)
    {
        var response = await AddAsync(token, productId, quantity, variantId);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<CartDto>(response);
    }

    /// <summary>The merchant edits a product (price, promotion, status) through the dashboard API.</summary>
    private Task<HttpResponseMessage> EditProductAsync(
        string token, ProductDetailsDto product, decimal price, decimal? promoPrice = null, string status = "Active") =>
        SendAsync(HttpMethod.Put, $"/api/v1/products/{product.Id}", token, new
        {
            name = product.Name, sku = product.Sku, price, promoPrice, lowStockThreshold = 5, status,
        });

    private async Task<VariantDto> AddVariantAsync(string token, int productId, string size, string sku, int stock, decimal? price = null)
    {
        var response = await SendAsync(HttpMethod.Post, $"/api/v1/products/{productId}/variants", token,
            new { size, sku, price, initialStock = stock });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<VariantDto>(response);
    }

    [Test]
    public async Task The_cart_uses_todays_price_and_the_same_product_adds_to_its_line()
    {
        var fashion = await MerchantAsync("fashion");
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", price: 50m, initialStock: 5);
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        await AddOkAsync(customer.AccessToken, shirt.Id, 2);
        var cart = await AddOkAsync(customer.AccessToken, shirt.Id, 1);

        cart.Lines.Single().ShouldSatisfyAllConditions(
            l => l.Quantity.ShouldBe(3),
            l => l.UnitPrice.ShouldBe(50m),
            l => l.LineTotal.ShouldBe(150m),
            l => l.Available.ShouldBe(5),
            l => l.Problem.ShouldBeNull());
        cart.ItemCount.ShouldBe(3);
        cart.CanCheckout.ShouldBeTrue();

        // The merchant starts a promotion: the cart shows the new price at once (nothing is stored in the cart).
        (await EditProductAsync(fashion.Token, shirt, price: 50m, promoPrice: 40m)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await CartAsync(customer.AccessToken)).Subtotal.ShouldBe(120m);
    }

    [Test]
    public async Task The_quantity_is_limited_by_the_stock()
    {
        var fashion = await MerchantAsync("fashion");
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", initialStock: 2);
        var soldOut = await CreateProductAsync(fashion.Token, "CH-02", "Chemise épuisée", initialStock: 0);
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        var tooMany = await AddAsync(customer.AccessToken, shirt.Id, 3);
        tooMany.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(tooMany)).ShouldBe("Il ne reste que 2 unité(s) en stock.");

        var cart = await AddOkAsync(customer.AccessToken, shirt.Id, 2);
        (await AddAsync(customer.AccessToken, shirt.Id, 1)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var lineId = cart.Lines.Single().Id;
        (await ShopAsync(HttpMethod.Put, "fashion", $"/cart/items/{lineId}", new { quantity = 3 }, customer.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var reduced = await ShopAsync(HttpMethod.Put, "fashion", $"/cart/items/{lineId}", new { quantity = 1 }, customer.AccessToken);
        reduced.StatusCode.ShouldBe(HttpStatusCode.OK, await reduced.Content.ReadAsStringAsync());
        (await ReadAsync<CartDto>(reduced)).Lines.Single().Quantity.ShouldBe(1);

        var none = await AddAsync(customer.AccessToken, soldOut.Id);
        none.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(none)).ShouldBe("Ce produit est en rupture de stock.");

        var zero = await AddAsync(customer.AccessToken, shirt.Id, 0);
        zero.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(zero, "quantity")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task A_product_with_options_needs_one_of_its_own_variants()
    {
        var fashion = await MerchantAsync("fashion");
        var tshirt = await CreateProductAsync(fashion.Token, "TS-01", "T-shirt", price: 30m);
        var medium = await AddVariantAsync(fashion.Token, tshirt.Id, "M", "TS-01-M", stock: 4);
        await AddVariantAsync(fashion.Token, tshirt.Id, "L", "TS-01-L", stock: 1, price: 32m);
        var cap = await CreateProductAsync(fashion.Token, "CA-01", "Casquette");
        var capVariant = await AddVariantAsync(fashion.Token, cap.Id, "U", "CA-01-U", stock: 3);
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        var noOption = await AddAsync(customer.AccessToken, tshirt.Id);
        noOption.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(noOption, "variantId")).ShouldNotBeEmpty();

        // A variant of ANOTHER product cannot be used.
        var wrongVariant = await AddAsync(customer.AccessToken, tshirt.Id, variantId: capVariant.Id);
        wrongVariant.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(wrongVariant, "variantId")).ShouldNotBeEmpty();

        var cart = await AddOkAsync(customer.AccessToken, tshirt.Id, 2, medium.Id);

        cart.Lines.Single().ShouldSatisfyAllConditions(
            l => l.VariantId.ShouldBe(medium.Id),
            l => l.VariantLabel.ShouldBe("M"),
            l => l.UnitPrice.ShouldBe(30m),
            l => l.Available.ShouldBe(4));
    }

    [Test]
    public async Task Inactive_products_and_other_shops_products_cannot_be_added()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var hidden = await CreateProductAsync(fashion.Token, "CH-02", status: "Inactive", initialStock: 5);
        var vase = await CreateProductAsync(deco.Token, "VA-01", "Vase", initialStock: 5);
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        (await AddAsync(customer.AccessToken, hidden.Id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await AddAsync(customer.AccessToken, vase.Id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CartAsync(customer.AccessToken)).Lines.ShouldBeEmpty();
    }

    [Test]
    public async Task A_line_that_can_no_longer_be_ordered_is_flagged()
    {
        var fashion = await MerchantAsync("fashion");
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", price: 50m, initialStock: 5);
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");
        await AddOkAsync(customer.AccessToken, shirt.Id, 2);

        (await EditProductAsync(fashion.Token, shirt, price: 50m, status: "Inactive")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var cart = await CartAsync(customer.AccessToken);
        cart.Lines.Single().Problem.ShouldBe("Ce produit n'est plus disponible.");
        cart.CanCheckout.ShouldBeFalse();
        cart.Subtotal.ShouldBe(0m);

        // The customer can still remove it.
        var removed = await ShopAsync(HttpMethod.Delete, "fashion", $"/cart/items/{cart.Lines.Single().Id}", token: customer.AccessToken);
        removed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<CartDto>(removed)).Lines.ShouldBeEmpty();
    }

    [Test]
    public async Task Each_customer_has_their_own_cart()
    {
        var fashion = await MerchantAsync("fashion");
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", initialStock: 5);
        var (amina, _) = await SignUpAsync("fashion", email: "amina@mail.tn");
        var (sami, _) = await SignUpAsync("fashion", email: "sami@mail.tn");
        var aminaLine = (await AddOkAsync(amina.AccessToken, shirt.Id, 2)).Lines.Single().Id;

        (await CartAsync(sami.AccessToken)).Lines.ShouldBeEmpty();
        (await ShopAsync(HttpMethod.Put, "fashion", $"/cart/items/{aminaLine}", new { quantity = 1 }, sami.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ShopAsync(HttpMethod.Delete, "fashion", $"/cart/items/{aminaLine}", token: sami.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await CartAsync(amina.AccessToken)).Lines.Single().Quantity.ShouldBe(2); // untouched
    }

    [Test]
    public async Task Only_a_signed_in_customer_of_the_shop_has_a_cart()
    {
        var fashion = await MerchantAsync("fashion");
        await MerchantAsync("deco");
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        (await ShopAsync(HttpMethod.Get, "fashion", "/cart")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ShopAsync(HttpMethod.Get, "fashion", "/cart", token: fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ShopAsync(HttpMethod.Get, "deco", "/cart", token: customer.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_browser_cart_is_merged_into_the_server_cart_at_login()
    {
        var fashion = await MerchantAsync("fashion");
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", initialStock: 10);
        var dress = await CreateProductAsync(fashion.Token, "RB-01", "Robe", initialStock: 3);
        var hidden = await CreateProductAsync(fashion.Token, "CH-02", "Chemise retirée", status: "Inactive", initialStock: 5);
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");
        await AddOkAsync(customer.AccessToken, shirt.Id, 1); // already in the server cart

        var response = await ShopAsync(HttpMethod.Post, "fashion", "/cart/merge", new
        {
            items = new object[]
            {
                new { productId = shirt.Id, quantity = 2 },
                new { productId = dress.Id, quantity = 10 },
                new { productId = hidden.Id, quantity = 1 },
                new { productId = 999_999, quantity = 1 },
            },
        }, customer.AccessToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var result = await ReadAsync<CartMergeResultDto>(response);

        result.Cart.Lines.Select(l => (l.ProductId, l.Quantity)).ShouldBe(new[] { (shirt.Id, 3), (dress.Id, 3) });
        result.Notices.Count.ShouldBe(3);
        result.Notices.ShouldContain("« Robe » : quantité ramenée à 3 (stock disponible).");
        result.Notices.ShouldContain("« Chemise retirée » n'est plus disponible et n'a pas été ajouté à votre panier.");
        result.Notices.ShouldContain("Un article n'est plus disponible et n'a pas été ajouté à votre panier.");
    }
}
