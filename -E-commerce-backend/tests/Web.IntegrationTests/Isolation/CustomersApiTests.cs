using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Customers;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Customer management, merchant side (Phase 5, spec 4.8, D33): list with totals, file, history, rename only,
/// block / unblock with a reason (effective at once), internal notes never shown to the customer, roles, shops.
/// </summary>
public class CustomersApiTests : OrderApiTestBase
{
    private const string Path = "/api/v1/customers";

    private async Task<PagedResult<CustomerListItemDto>> ListAsync(string token, string query = "")
    {
        var response = await SendAsync(HttpMethod.Get, $"{Path}{query}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<PagedResult<CustomerListItemDto>>(response);
    }

    private async Task<int> IdOfAsync(string token, string email) =>
        (await ListAsync(token, $"?search={Uri.EscapeDataString(email)}")).Items.Single().Id;

    private async Task<CustomerDetailsDto> FileAsync(string token, int id)
    {
        var response = await SendAsync(HttpMethod.Get, $"{Path}/{id}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<CustomerDetailsDto>(response);
    }

    /// <summary>Delivers an order (all steps), so it counts in the total spent.</summary>
    private async Task DeliverAsync(string token, int number)
    {
        await MoveAsync(token, number, "Pending", "Confirmed");
        await MoveAsync(token, number, "Confirmed", "Preparing");
        await MoveAsync(token, number, "Preparing", "Shipped");
        await MoveAsync(token, number, "Shipped", "Delivered");
    }

    // ─── List and file ───────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task The_list_shows_each_customers_orders_and_only_delivered_orders_count_as_spent()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token, fee: 7m);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 50);
        var amina = await CustomerAsync("amina@mail.tn");
        var sami = await CustomerAsync("sami@mail.tn");
        await CustomerAsync("nadia@mail.tn"); // never ordered

        await AddToCartAsync(amina, shirt.Id, 2);
        var delivered = await PlaceAsync(amina, delivery.Id);   // 107, delivered
        await DeliverAsync(shop.Token, delivered.Number);
        await AddToCartAsync(amina, shirt.Id, 1);
        var cancelled = await PlaceAsync(amina, delivery.Id);   // 57, cancelled: not spent
        await MoveAsync(shop.Token, cancelled.Number, "Pending", "Cancelled");
        await AddToCartAsync(sami, shirt.Id, 1);
        await PlaceAsync(sami, delivery.Id);                     // 57, pending: not spent

        // Another shop's customers never appear.
        var deco = await MerchantAsync("deco");
        await CustomerAsync("amina@mail.tn", "deco");

        var all = await ListAsync(shop.Token);
        all.Total.ShouldBe(3);
        var aminaRow = all.Items.Single(c => c.Email == "amina@mail.tn");
        aminaRow.ShouldSatisfyAllConditions(
            c => c.OrderCount.ShouldBe(2),
            c => c.TotalSpent.ShouldBe(107m),
            c => c.LastOrderAt.ShouldNotBeNull(),
            c => c.IsBlocked.ShouldBeFalse());
        all.Items.Single(c => c.Email == "sami@mail.tn").TotalSpent.ShouldBe(0m);
        all.Items.Single(c => c.Email == "nadia@mail.tn").ShouldSatisfyAllConditions(
            c => c.OrderCount.ShouldBe(0),
            c => c.LastOrderAt.ShouldBeNull());

        (await ListAsync(shop.Token, "?sort=TotalSpent")).Items[0].Email.ShouldBe("amina@mail.tn");
        (await ListAsync(shop.Token, "?sort=LastOrder")).Items[^1].Email.ShouldBe("nadia@mail.tn");
        (await ListAsync(shop.Token, "?search=SAMI%40")).Items.Single().Email.ShouldBe("sami@mail.tn"); // case-insensitive
        (await ListAsync(shop.Token, "?pageSize=2&page=2")).Items.Count.ShouldBe(1);
        (await ListAsync(deco.Token)).Items.Single().ShouldSatisfyAllConditions(
            c => c.Email.ShouldBe("amina@mail.tn"),
            c => c.OrderCount.ShouldBe(0)); // the same person in another shop is another customer (D13)
    }

    [Test]
    public async Task The_customer_file_has_the_addresses_the_statistics_and_the_order_history()
    {
        var (shop, _, customer, order) = await OrderedAsync(quantity: 2, price: 50m);
        await DeliverAsync(shop.Token, order.Number);
        var id = await IdOfAsync(shop.Token, "client@fashion.tn");

        var file = await FileAsync(shop.Token, id);
        file.ShouldSatisfyAllConditions(
            f => f.FullName.ShouldBe("Sami Trabelsi"),
            f => f.OrderCount.ShouldBe(1),
            f => f.DeliveredOrderCount.ShouldBe(1),
            f => f.TotalSpent.ShouldBe(107m),
            f => f.Addresses.Single().City.ShouldBe("Tunis"),
            f => f.NoteCount.ShouldBe(0),
            f => f.RegisteredAt.ShouldBeGreaterThan(DateTimeOffset.MinValue));

        var history = await ReadAsync<PagedResult<CustomerFileOrderDto>>(
            await SendAsync(HttpMethod.Get, $"{Path}/{id}/orders", shop.Token));
        history.Items.Single().ShouldSatisfyAllConditions(
            o => o.Reference.ShouldBe("#1001"),
            o => o.ItemCount.ShouldBe(2),
            o => o.Status.ShouldBe(OrderStatus.Delivered),
            o => o.PaymentStatus.ShouldBe(PaymentStatus.Paid));
    }

    [Test]
    public async Task Another_shop_cannot_see_or_change_a_customer()
    {
        var (fashion, _, _, _) = await OrderedAsync();
        var id = await IdOfAsync(fashion.Token, "client@fashion.tn");
        var deco = await MerchantAsync("deco");

        (await SendAsync(HttpMethod.Get, $"{Path}/{id}", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{Path}/{id}/orders", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{Path}/{id}/notes", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{Path}/{id}", deco.Token, new { fullName = "Pirate" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, $"{Path}/{id}/block", deco.Token, new { reason = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, $"{Path}/{id}/notes", deco.Token, new { text = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        // ?storeId= is ignored: the shop always comes from the token.
        (await ListAsync(deco.Token, $"?storeId={fashion.StoreId}")).Items.ShouldBeEmpty();

        var file = await FileAsync(fashion.Token, id);
        file.ShouldSatisfyAllConditions(f => f.FullName.ShouldBe("Sami Trabelsi"), f => f.IsBlocked.ShouldBeFalse());
    }

    [TestCase(StoreRole.Administrator, HttpStatusCode.OK, HttpStatusCode.OK)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.OK, HttpStatusCode.OK)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.ProductManager, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    public async Task Each_role_gets_the_customer_actions_of_its_permissions(StoreRole role, HttpStatusCode read, HttpStatusCode manage)
    {
        var (shop, _, _, _) = await OrderedAsync();
        var id = await IdOfAsync(shop.Token, "client@fashion.tn");
        var token = await StaffTokenAsync(shop.StoreId, role);

        (await SendAsync(HttpMethod.Get, Path, token)).StatusCode.ShouldBe(read);
        (await SendAsync(HttpMethod.Get, $"{Path}/{id}", token)).StatusCode.ShouldBe(read);
        (await SendAsync(HttpMethod.Get, $"{Path}/{id}/notes", token)).StatusCode.ShouldBe(read);
        (await SendAsync(HttpMethod.Put, $"{Path}/{id}", token, new { fullName = "Sami T." })).StatusCode.ShouldBe(manage);
        var note = await SendAsync(HttpMethod.Post, $"{Path}/{id}/notes", token, new { text = "Rappeler demain" });
        note.StatusCode.ShouldBe(manage == HttpStatusCode.OK ? HttpStatusCode.Created : manage);
        (await SendAsync(HttpMethod.Post, $"{Path}/{id}/block", token, new { reason = "Test" })).StatusCode.ShouldBe(manage);
    }

    // ─── Rename ──────────────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Renaming_changes_only_the_name_and_is_audited()
    {
        var (shop, _, customer, _) = await OrderedAsync();
        var id = await IdOfAsync(shop.Token, "client@fashion.tn");

        var response = await SendAsync(HttpMethod.Put, $"{Path}/{id}", shop.Token,
            new { fullName = "  Sami Ben Trabelsi ", email = "pirate@mail.tn", phone = "20000000" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await ReadAsync<CustomerDetailsDto>(response)).ShouldSatisfyAllConditions(
            f => f.FullName.ShouldBe("Sami Ben Trabelsi"),
            f => f.Email.ShouldBe("client@fashion.tn")); // the login never changes here
        (await SendAsync(HttpMethod.Put, $"{Path}/{id}", shop.Token, new { fullName = " " })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // The customer sees their new name; they can still log in with the same email.
        var me = await ShopAsync(HttpMethod.Get, "fashion", "/account/me", token: customer.Token);
        (await me.Content.ReadAsStringAsync()).ShouldContain("Sami Ben Trabelsi");
        (await CustomerLoginAsync("fashion", "client@fashion.tn")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var db = CreateContext(null);
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == AuditActions.CustomerRenamed);
        audit.ShouldSatisfyAllConditions(
            a => a.StoreId.ShouldBe(shop.StoreId),
            a => a.EntityId.ShouldBe(id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            a => a.NewValues.ShouldNotBeNull().ShouldContain("Sami Ben Trabelsi"));
    }

    // ─── Block / unblock ─────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Blocking_needs_a_reason_and_takes_effect_at_once_and_unblocking_gives_access_back()
    {
        var (shop, _, customer, _) = await OrderedAsync();
        var id = await IdOfAsync(shop.Token, "client@fashion.tn");

        (await SendAsync(HttpMethod.Post, $"{Path}/{id}/block", shop.Token, new { reason = "  " }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var blocked = await SendAsync(HttpMethod.Post, $"{Path}/{id}/block", shop.Token, new { reason = "Colis refusés trois fois" });
        blocked.StatusCode.ShouldBe(HttpStatusCode.OK, await blocked.Content.ReadAsStringAsync());
        (await ReadAsync<CustomerDetailsDto>(blocked)).ShouldSatisfyAllConditions(
            f => f.IsBlocked.ShouldBeTrue(),
            f => f.BlockedReason.ShouldBe("Colis refusés trois fois"));
        (await SendAsync(HttpMethod.Post, $"{Path}/{id}/block", shop.Token, new { reason = "Encore" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // The open session is refused at once, and so is a new login.
        (await ShopAsync(HttpMethod.Get, "fashion", "/account/me", token: customer.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CustomerLoginAsync("fashion", "client@fashion.tn")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ListAsync(shop.Token, "?status=Blocked")).Items.Single().Id.ShouldBe(id);
        (await ListAsync(shop.Token, "?status=Active")).Items.ShouldBeEmpty();

        var unblocked = await SendAsync(HttpMethod.Post, $"{Path}/{id}/unblock", shop.Token);
        unblocked.StatusCode.ShouldBe(HttpStatusCode.OK, await unblocked.Content.ReadAsStringAsync());
        (await ReadAsync<CustomerDetailsDto>(unblocked)).ShouldSatisfyAllConditions(
            f => f.IsBlocked.ShouldBeFalse(),
            f => f.BlockedReason.ShouldBeNull());
        (await SendAsync(HttpMethod.Post, $"{Path}/{id}/unblock", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustomerLoginAsync("fashion", "client@fashion.tn")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var db = CreateContext(null);
        (await db.AuditLogs.CountAsync(a => a.Action == AuditActions.CustomerBlocked && a.StoreId == shop.StoreId)).ShouldBe(1);
        (await db.AuditLogs.CountAsync(a => a.Action == AuditActions.CustomerUnblocked && a.StoreId == shop.StoreId)).ShouldBe(1);
    }

    // ─── Notes ───────────────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Internal_notes_are_dated_signed_newest_first_and_never_shown_to_the_customer()
    {
        var (shop, _, customer, order) = await OrderedAsync();
        var id = await IdOfAsync(shop.Token, "client@fashion.tn");
        var service = await StaffTokenAsync(shop.StoreId, StoreRole.CustomerService);

        (await SendAsync(HttpMethod.Post, $"{Path}/{id}/notes", service, new { text = "Préfère être appelé le soir" }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        Factory.Clock.Now = Factory.Clock.Now.AddMinutes(5);
        var second = await SendAsync(HttpMethod.Post, $"{Path}/{id}/notes", shop.Token, new { text = "  Client fidèle, geste commercial OK  " });
        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());
        (await SendAsync(HttpMethod.Post, $"{Path}/{id}/notes", shop.Token, new { text = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var notes = await ReadAsync<List<CustomerNoteDto>>(await SendAsync(HttpMethod.Get, $"{Path}/{id}/notes", shop.Token));
        notes.Select(n => n.Text).ShouldBe(new[] { "Client fidèle, geste commercial OK", "Préfère être appelé le soir" });
        notes[0].IsMine.ShouldBeTrue();
        notes[1].IsMine.ShouldBeFalse();
        notes.ShouldAllBe(n => !string.IsNullOrWhiteSpace(n.AuthorName));
        (await FileAsync(shop.Token, id)).NoteCount.ShouldBe(2);

        // Nothing of it reaches the customer.
        foreach (var path in new[] { "/account/me", "/account/orders", $"/account/orders/{order.Number}" })
        {
            var mine = await ShopAsync(HttpMethod.Get, "fashion", path, token: customer.Token);
            mine.StatusCode.ShouldBe(HttpStatusCode.OK);
            var body = await mine.Content.ReadAsStringAsync();
            body.ShouldNotContain("geste commercial");
            body.ShouldNotContain("appelé le soir");
        }
    }

    [Test]
    public async Task A_customer_token_cannot_use_the_merchant_customer_api()
    {
        var (shop, _, customer, _) = await OrderedAsync();

        (await SendAsync(HttpMethod.Get, Path, customer.Token)).StatusCode.ShouldBeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Get, $"{Path}/1/notes", customer.Token)).StatusCode.ShouldBeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
    }
}
