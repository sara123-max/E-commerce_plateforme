using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Application.Features.Storefront;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Merchant order management (Phase 5, US-020..023, US-036, D29, D30): lists, details from the order's copies, status
/// changes with their stock and payment effects, exactly-once stock, rollback, concurrency, comments, roles, shops.
/// </summary>
public class MerchantOrdersApiTests : OrderApiTestBase
{
    private const string Path = "/api/v1/orders";

    // ─── Lists and details ───────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task The_list_shows_the_shops_orders_newest_first_and_can_be_searched_and_filtered()
    {
        var fashion = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(fashion.Token);
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise", price: 50m, initialStock: 20);
        var amina = await CustomerAsync("amina@mail.tn", fullName: "Amina Ben Ali");
        var sami = await CustomerAsync("sami@mail.tn", fullName: "Sami Trabelsi");

        await AddToCartAsync(amina, shirt.Id, 1);
        var first = await PlaceAsync(amina, delivery.Id);
        await AddToCartAsync(sami, shirt.Id, 3);
        var second = await PlaceAsync(sami, delivery.Id);
        await MoveAsync(fashion.Token, second.Number, "Pending", "Confirmed");

        // Another shop's orders never appear.
        await OrderedAsync(subdomain: "deco");

        var all = await ReadAsync<PagedResult<MerchantOrderListItemDto>>(await SendAsync(HttpMethod.Get, Path, fashion.Token));
        all.Items.Select(o => o.Number).ShouldBe(new[] { second.Number, first.Number });
        all.Items[0].ShouldSatisfyAllConditions(
            o => o.Reference.ShouldBe("#1002"),
            o => o.CustomerName.ShouldBe("Sami Trabelsi"),
            o => o.ItemCount.ShouldBe(3),
            o => o.Total.ShouldBe(157m), // 3 × 50 + 7
            o => o.PaymentMethod.ShouldBe(PaymentMethod.CashOnDelivery),
            o => o.Status.ShouldBe(OrderStatus.Confirmed));

        async Task<int[]> Numbers(string query) =>
            [.. (await ReadAsync<PagedResult<MerchantOrderListItemDto>>(
                await SendAsync(HttpMethod.Get, $"{Path}?{query}", fashion.Token))).Items.Select(o => o.Number)];

        (await Numbers("search=%231001")).ShouldBe(new[] { 1001 });
        (await Numbers("search=amina")).ShouldBe(new[] { 1001 });
        (await Numbers("status=Confirmed")).ShouldBe(new[] { 1002 });
        // Dates are days of the shop's time zone (Tunis, UTC+1).
        var day = DateOnly.FromDateTime(first.PlacedAt.ToOffset(TimeSpan.FromHours(1)).DateTime);
        (await Numbers($"from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}")).ShouldBe(new[] { 1002, 1001 });
        (await Numbers($"to={day.AddDays(-1):yyyy-MM-dd}")).ShouldBeEmpty();
        (await Numbers($"from={day.AddDays(1):yyyy-MM-dd}")).ShouldBeEmpty();
        (await Numbers("pageSize=1&page=2")).ShouldBe(new[] { 1001 });

        var counts = await ReadAsync<List<OrderStatusCountDto>>(await SendAsync(HttpMethod.Get, $"{Path}/status-counts", fashion.Token));
        counts.Single(c => c.Status == OrderStatus.Pending).Count.ShouldBe(1);
        counts.Single(c => c.Status == OrderStatus.Confirmed).Count.ShouldBe(1);
        counts.Count.ShouldBe(7);
    }

    [Test]
    public async Task The_details_come_from_the_orders_copies_not_from_todays_catalogue()
    {
        var (shop, productId, _, order) = await OrderedAsync(price: 50m);

        (await SendAsync(HttpMethod.Put, $"/api/v1/products/{productId}", shop.Token,
                new { name = "Chemise renommée", sku = "CH-01", price = 80m, lowStockThreshold = 5, status = "Active" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var details = await MerchantOrderAsync(shop.Token, order.Number);

        details.ShouldSatisfyAllConditions(
            d => d.Items.Single().ProductName.ShouldBe("Chemise"),
            d => d.Items.Single().UnitPrice.ShouldBe(50m),
            d => d.Subtotal.ShouldBe(100m),
            d => d.Total.ShouldBe(107m),
            d => d.Customer.FullName.ShouldBe("Sami Trabelsi"),
            d => d.ShippingAddress.City.ShouldBe("Tunis"),
            d => d.PaymentStatus.ShouldBe(PaymentStatus.Pending),
            d => d.NextStatuses.ShouldBe(new[] { OrderStatus.Confirmed, OrderStatus.Cancelled }),
            d => d.History.Single().ChangedBy.ShouldBe("Client"),
            d => d.StockDeductedAt.ShouldBeNull());
    }

    [Test]
    public async Task Another_shop_cannot_read_change_or_comment_an_order()
    {
        var (fashion, _, _, order) = await OrderedAsync();
        var deco = await MerchantAsync("deco");

        (await SendAsync(HttpMethod.Get, $"{Path}/{order.Number}", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ChangeStatusAsync(deco.Token, order.Number, "Pending", "Cancelled")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, $"{Path}/{order.Number}/comments", deco.Token, new { text = "Vu" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{Path}/{order.Number}/comments", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        // ?storeId= is ignored: the shop always comes from the token.
        (await SendAsync(HttpMethod.Get, $"{Path}/{order.Number}?storeId={fashion.StoreId}", deco.Token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await MerchantOrderAsync(fashion.Token, order.Number)).Status.ShouldBe(OrderStatus.Pending);
    }

    [TestCase(StoreRole.Administrator, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.Created)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.Created)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.OK, HttpStatusCode.Forbidden, HttpStatusCode.Created)]
    [TestCase(StoreRole.ProductManager, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    public async Task Each_role_gets_the_order_actions_of_its_permissions(
        StoreRole role, HttpStatusCode read, HttpStatusCode changeStatus, HttpStatusCode comment)
    {
        var (shop, _, _, order) = await OrderedAsync();
        var token = await StaffTokenAsync(shop.StoreId, role);

        (await SendAsync(HttpMethod.Get, Path, token)).StatusCode.ShouldBe(read);
        (await SendAsync(HttpMethod.Post, $"{Path}/{order.Number}/comments", token, new { text = "Client rappelé" }))
            .StatusCode.ShouldBe(comment);
        (await ChangeStatusAsync(token, order.Number, "Pending", "Confirmed")).StatusCode.ShouldBe(changeStatus);
    }

    // ─── Status changes ──────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task An_order_follows_the_allowed_steps_and_each_step_is_in_its_history()
    {
        var (shop, _, customer, order) = await OrderedAsync();

        var confirmed = await MoveAsync(shop.Token, order.Number, "Pending", "Confirmed");
        confirmed.Order.NextStatuses.ShouldBe(new[] { OrderStatus.Preparing, OrderStatus.Cancelled });
        await MoveAsync(shop.Token, order.Number, "Confirmed", "Preparing");
        await MoveAsync(shop.Token, order.Number, "Preparing", "Shipped");
        var delivered = await MoveAsync(shop.Token, order.Number, "Shipped", "Delivered");

        delivered.Order.ShouldSatisfyAllConditions(
            o => o.Status.ShouldBe(OrderStatus.Delivered),
            o => o.PaymentStatus.ShouldBe(PaymentStatus.Paid),
            o => o.PaidAt.ShouldNotBeNull(),
            o => o.NextStatuses.ShouldBe(new[] { OrderStatus.Returned }),
            o => o.History.Select(h => (h.FromStatus, h.ToStatus)).ShouldBe(new (OrderStatus?, OrderStatus)[]
            {
                (null, OrderStatus.Pending),
                (OrderStatus.Pending, OrderStatus.Confirmed),
                (OrderStatus.Confirmed, OrderStatus.Preparing),
                (OrderStatus.Preparing, OrderStatus.Shipped),
                (OrderStatus.Shipped, OrderStatus.Delivered),
            }),
            o => o.History.Last().ChangedBy.ShouldNotBe("Client"));

        // The customer sees the new status in their account.
        var mine = await ShopAsync(HttpMethod.Get, "fashion", $"/account/orders/{order.Number}", token: customer.Token);
        (await mine.Content.ReadAsStringAsync()).ShouldContain("\"status\":\"Delivered\"");
    }

    [TestCase("Pending", "Shipped")]
    [TestCase("Pending", "Delivered")]
    [TestCase("Pending", "Returned")]
    public async Task Skipping_steps_is_refused(string from, string to)
    {
        var (shop, _, _, order) = await OrderedAsync();

        var response = await ChangeStatusAsync(shop.Token, order.Number, from, to);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(response)).ShouldNotBeNull().ShouldContain("Impossible de passer");
        (await MerchantOrderAsync(shop.Token, order.Number)).History.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_cancelled_order_cannot_change_any_more()
    {
        var (shop, _, _, order) = await OrderedAsync();
        await MoveAsync(shop.Token, order.Number, "Pending", "Cancelled");

        (await ChangeStatusAsync(shop.Token, order.Number, "Cancelled", "Confirmed")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await MerchantOrderAsync(shop.Token, order.Number)).ShouldSatisfyAllConditions(
            o => o.NextStatuses.ShouldBeEmpty(),
            o => o.PaymentStatus.ShouldBe(PaymentStatus.Failed));
    }

    // ─── Stock (D22, D30) ────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task The_stock_is_taken_once_at_confirmation_not_when_the_order_is_placed()
    {
        var (shop, productId, _, order) = await OrderedAsync(stock: 5, quantity: 2);

        (await StockAsync(shop.StoreId, productId)).ShouldBe(5); // placing the order does not touch the stock
        var before = await ReadAsync<PublicProductDto>(await ShopAsync(HttpMethod.Get, "fashion", $"/products/{productId}"));
        before.Available.ShouldBe(3); // 5 − 2 kept for the Pending order

        await MoveAsync(shop.Token, order.Number, "Pending", "Confirmed");
        (await StockAsync(shop.StoreId, productId)).ShouldBe(3);
        await MoveAsync(shop.Token, order.Number, "Confirmed", "Preparing");
        await MoveAsync(shop.Token, order.Number, "Preparing", "Shipped");
        (await StockAsync(shop.StoreId, productId)).ShouldBe(3); // no second deduction

        var after = await ReadAsync<PublicProductDto>(await ShopAsync(HttpMethod.Get, "fashion", $"/products/{productId}"));
        after.Available.ShouldBe(3);

        await using var context = CreateContext(shop.StoreId);
        var movement = await context.StockMovements.Where(m => m.Reference == "#1001").SingleAsync();
        movement.ShouldSatisfyAllConditions(
            m => m.Type.ShouldBe(StockMovementType.Out),
            m => m.Quantity.ShouldBe(-2),
            m => m.StockAfter.ShouldBe(3));
        (await MerchantOrderAsync(shop.Token, order.Number)).StockDeductedAt.ShouldNotBeNull();
    }

    [Test]
    public async Task A_double_click_or_two_users_confirm_only_once()
    {
        var (shop, productId, _, order) = await OrderedAsync(stock: 5, quantity: 2);
        var manager = await StaffTokenAsync(shop.StoreId, StoreRole.OrderManager);

        var responses = await Task.WhenAll(
            ChangeStatusAsync(shop.Token, order.Number, "Pending", "Confirmed"),
            ChangeStatusAsync(manager, order.Number, "Pending", "Confirmed"));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        var refused = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync<ProblemDetails>(refused)).Detail.ShouldNotBeNull().ShouldContain("Rechargez");

        (await StockAsync(shop.StoreId, productId)).ShouldBe(3);
        await using var context = CreateContext(shop.StoreId);
        (await context.StockMovements.CountAsync(m => m.Reference == "#1001")).ShouldBe(1);
        (await MerchantOrderAsync(shop.Token, order.Number)).History.Count.ShouldBe(2);
    }

    [Test]
    public async Task Cancelling_a_pending_order_gives_nothing_back_because_nothing_was_taken()
    {
        var (shop, productId, _, order) = await OrderedAsync(stock: 5, quantity: 2);

        await MoveAsync(shop.Token, order.Number, "Pending", "Cancelled");

        (await StockAsync(shop.StoreId, productId)).ShouldBe(5);
        await using var context = CreateContext(shop.StoreId);
        (await context.StockMovements.CountAsync(m => m.Reference == "#1001")).ShouldBe(0);
    }

    [TestCase("Confirmed")]
    [TestCase("Preparing")]
    public async Task Cancelling_a_confirmed_order_gives_the_stock_back_once(string cancelFrom)
    {
        var (shop, productId, _, order) = await OrderedAsync(stock: 5, quantity: 2);
        await MoveAsync(shop.Token, order.Number, "Pending", "Confirmed");
        if (cancelFrom == "Preparing")
        {
            await MoveAsync(shop.Token, order.Number, "Confirmed", "Preparing");
        }

        await MoveAsync(shop.Token, order.Number, cancelFrom, "Cancelled");
        // Sent again (double click): refused, nothing given back twice.
        (await ChangeStatusAsync(shop.Token, order.Number, cancelFrom, "Cancelled")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await StockAsync(shop.StoreId, productId)).ShouldBe(5);
        await using var context = CreateContext(shop.StoreId);
        var movements = await context.StockMovements.Where(m => m.Reference == "#1001").OrderBy(m => m.Id).ToListAsync();
        movements.Select(m => (m.Type, m.Quantity)).ShouldBe(new[] { (StockMovementType.Out, -2), (StockMovementType.In, 2) });
        movements[1].Reason.ShouldBe("Annulation — commande #1001");
    }

    [TestCase(true, 5)]
    [TestCase(false, 3)]
    public async Task A_returned_order_goes_back_to_stock_only_if_the_merchant_says_so(bool restock, int expectedStock)
    {
        var (shop, productId, _, order) = await OrderedAsync(stock: 5, quantity: 2);
        await MoveAsync(shop.Token, order.Number, "Pending", "Confirmed");
        await MoveAsync(shop.Token, order.Number, "Confirmed", "Preparing");
        await MoveAsync(shop.Token, order.Number, "Preparing", "Shipped");
        await MoveAsync(shop.Token, order.Number, "Shipped", "Delivered");

        var returned = await MoveAsync(shop.Token, order.Number, "Delivered", "Returned", restock);

        (await StockAsync(shop.StoreId, productId)).ShouldBe(expectedStock);
        returned.Order.ShouldSatisfyAllConditions(
            o => o.PaymentStatus.ShouldBe(PaymentStatus.Refunded),
            o => (o.StockRestoredAt is not null).ShouldBe(restock));
    }

    [Test]
    public async Task A_refused_parcel_is_returned_to_stock_and_its_payment_failed()
    {
        var (shop, productId, _, order) = await OrderedAsync(stock: 5, quantity: 2);
        await MoveAsync(shop.Token, order.Number, "Pending", "Confirmed");
        await MoveAsync(shop.Token, order.Number, "Confirmed", "Preparing");
        await MoveAsync(shop.Token, order.Number, "Preparing", "Shipped");

        var returned = await MoveAsync(shop.Token, order.Number, "Shipped", "Returned");

        returned.Order.PaymentStatus.ShouldBe(PaymentStatus.Failed);
        (await StockAsync(shop.StoreId, productId)).ShouldBe(5);
    }

    [Test]
    public async Task The_variants_stock_and_the_products_total_are_taken_together()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token);
        var tshirt = await CreateProductAsync(shop.Token, "TS-01", "T-shirt", price: 30m);
        var m = await SendAsync(HttpMethod.Post, $"/api/v1/products/{tshirt.Id}/variants", shop.Token,
            new { size = "M", sku = "TS-01-M", initialStock = 4 });
        m.StatusCode.ShouldBe(HttpStatusCode.Created, await m.Content.ReadAsStringAsync());
        var variantId = (await ReadAsync<Application.Features.Catalogue.Products.VariantDto>(m)).Id;
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, tshirt.Id, 3, variantId);
        var order = await PlaceAsync(customer, delivery.Id);

        await MoveAsync(shop.Token, order.Number, "Pending", "Confirmed");

        (await StockAsync(shop.StoreId, tshirt.Id, variantId)).ShouldBe(1);
        (await StockAsync(shop.StoreId, tshirt.Id)).ShouldBe(1);
    }

    [Test]
    public async Task When_one_line_has_no_stock_left_nothing_is_confirmed_and_nothing_is_taken()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 5);
        var pants = await CreateProductAsync(shop.Token, "PA-01", "Pantalon", price: 60m, initialStock: 2);
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, 2);
        await AddToCartAsync(customer, pants.Id, 2);
        var order = await PlaceAsync(customer, delivery.Id);

        // Meanwhile, the merchant counts the trousers again: only 1 left.
        (await SendAsync(HttpMethod.Post, $"/api/v1/products/{pants.Id}/stock-movements", shop.Token,
                new { type = "Adjustment", quantity = 1, reason = "Inventaire" }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var response = await ChangeStatusAsync(shop.Token, order.Number, "Pending", "Confirmed");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(response)).ShouldNotBeNull().ShouldContain("Pantalon");
        (await StockAsync(shop.StoreId, shirt.Id)).ShouldBe(5); // the first line was rolled back too
        (await StockAsync(shop.StoreId, pants.Id)).ShouldBe(1);
        (await MerchantOrderAsync(shop.Token, order.Number)).ShouldSatisfyAllConditions(
            o => o.Status.ShouldBe(OrderStatus.Pending),
            o => o.History.Count.ShouldBe(1),
            o => o.StockDeductedAt.ShouldBeNull());
    }

    [Test]
    public async Task An_order_whose_product_was_deleted_cannot_be_confirmed_but_can_be_cancelled()
    {
        var (shop, productId, _, order) = await OrderedAsync();
        (await SendAsync(HttpMethod.Delete, $"/api/v1/products/{productId}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var confirm = await ChangeStatusAsync(shop.Token, order.Number, "Pending", "Confirmed");
        confirm.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(confirm)).ShouldNotBeNull().ShouldContain("supprimé du catalogue");

        await MoveAsync(shop.Token, order.Number, "Pending", "Cancelled");
        (await MerchantOrderAsync(shop.Token, order.Number)).Items.Single().ProductName.ShouldBe("Chemise");
    }

    // ─── Comments (US-023) ───────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Staff_comments_are_dated_signed_and_never_shown_to_the_customer()
    {
        var (shop, _, customer, order) = await OrderedAsync();
        var service = await StaffTokenAsync(shop.StoreId, StoreRole.CustomerService);

        var added = await SendAsync(HttpMethod.Post, $"{Path}/{order.Number}/comments", service,
            new { text = "  Client rappelé : livrer après 17 h  " });
        added.StatusCode.ShouldBe(HttpStatusCode.Created, await added.Content.ReadAsStringAsync());
        (await SendAsync(HttpMethod.Post, $"{Path}/{order.Number}/comments", service, new { text = " " }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var comments = await ReadAsync<List<OrderCommentDto>>(await SendAsync(HttpMethod.Get, $"{Path}/{order.Number}/comments", shop.Token));
        comments.Single().ShouldSatisfyAllConditions(
            c => c.Text.ShouldBe("Client rappelé : livrer après 17 h"),
            c => c.IsMine.ShouldBeFalse(),
            c => c.AuthorName.ShouldNotBeNullOrWhiteSpace());
        (await MerchantOrderAsync(shop.Token, order.Number)).CommentCount.ShouldBe(1);

        // Written in the shop's audit log, with its author and the order.
        await using (var db = CreateContext(shop.StoreId))
        {
            var line = await db.AuditLogs.SingleAsync(a => a.Action == CleanArchitecture.Domain.Constants.AuditActions.OrderCommentAdded);
            line.StoreId.ShouldBe(shop.StoreId);
            line.EntityType.ShouldBe("Order");
            line.EntityId.ShouldBe(order.Number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            line.UserId.ShouldNotBeNullOrWhiteSpace();
            line.NewValues.ShouldNotBeNull().ShouldContain("17 h");
        }

        var mine = await ShopAsync(HttpMethod.Get, "fashion", $"/account/orders/{order.Number}", token: customer.Token);
        mine.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await mine.Content.ReadAsStringAsync()).ShouldNotContain("rappelé");
    }

    [Test]
    public async Task A_customer_token_cannot_use_the_merchant_order_api()
    {
        var (_, _, customer, order) = await OrderedAsync();

        (await SendAsync(HttpMethod.Get, Path, customer.Token)).StatusCode.ShouldBeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
        (await ChangeStatusAsync(customer.Token, order.Number, "Pending", "Confirmed"))
            .StatusCode.ShouldBeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
    }
}
