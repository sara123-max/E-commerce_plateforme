using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Notifications;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Notifications (Phase 5, D32): created in the same transaction as the order event, sent by the outbox with retries
/// and no duplicates, and the bell API where each staff member only sees their own notifications.
/// </summary>
public class NotificationsApiTests : OrderApiTestBase
{
    private const string Path = "/api/v1/notifications";

    /// <summary>One run of the sending worker (disabled in the tests, run on demand).</summary>
    private Task<int> RunOutboxAsync() => Factory.Services.GetRequiredService<NotificationOutbox>().RunOnceAsync(CancellationToken.None);

    private static async Task<List<Notification>> NotificationsAsync(int storeId)
    {
        await using var db = CreateContext(storeId);
        return await db.Notifications.AsNoTracking().OrderBy(n => n.Id).ToListAsync();
    }

    private async Task<PagedResult<NotificationDto>> BellAsync(string token, string query = "")
    {
        var response = await SendAsync(HttpMethod.Get, $"{Path}{query}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<PagedResult<NotificationDto>>(response);
    }

    private async Task<int> UnreadAsync(string token) =>
        (await ReadAsync<UnreadNotificationsDto>(await SendAsync(HttpMethod.Get, $"{Path}/unread-count", token))).Count;

    private IReadOnlyList<Auth.CapturingMessageSender.SentMessage> Sent(string channel) =>
        [.. Factory.Messages.Messages.Where(m => m.Channel == channel)];

    // ─── Created with the order event ────────────────────────────────────────────────────────────────

    [Test]
    public async Task A_new_order_notifies_the_staff_who_read_orders_and_emails_the_shop_once()
    {
        var shop = await MerchantAsync("fashion");
        var manager = await StaffTokenAsync(shop.StoreId, StoreRole.OrderManager);
        var productManager = await StaffTokenAsync(shop.StoreId, StoreRole.ProductManager);
        var delivery = await DeliveryAsync(shop.Token);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 5);
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, 2);
        Factory.Messages.Clear();

        var order = await PlaceAsync(customer, delivery.Id);

        // In the bell of the Owner and of the order manager, not of the product manager.
        var ownerBell = await BellAsync(shop.Token);
        ownerBell.Items.Single().ShouldSatisfyAllConditions(
            n => n.Type.ShouldBe(NotificationType.NewOrder),
            n => n.Title.ShouldBe("Nouvelle commande #1001"),
            n => n.Body.ShouldContain("107,000 TND"),
            n => n.Link.ShouldBe("/dashboard/orders/1001"),
            n => n.OrderNumber.ShouldBe(order.Number),
            n => n.IsRead.ShouldBeFalse());
        (await BellAsync(manager)).Items.Count.ShouldBe(1);
        (await BellAsync(productManager)).Items.ShouldBeEmpty();

        // The shop's email waits in the outbox; nothing is sent during the customer's request.
        Sent("email").ShouldBeEmpty();
        (await RunOutboxAsync()).ShouldBe(1);
        string ownerEmail;
        await using (var db = CreateContext(shop.StoreId))
        {
            var ownerId = await db.StoreMembers.Where(m => m.Role == StoreRole.Owner).Select(m => m.UserId).SingleAsync();
            ownerEmail = (await db.Users.Where(u => u.Id == ownerId).Select(u => u.Email).SingleAsync())!;
        }

        var email = Sent("email").Single();
        email.To.ShouldBe(ownerEmail);
        email.Text.ShouldContain("Nouvelle commande #1001");
        email.Text.ShouldContain("2 × Chemise");
        email.Text.ShouldContain("12 rue de Marseille");

        // Running the outbox again sends nothing twice.
        (await RunOutboxAsync()).ShouldBe(0);
        Sent("email").Count.ShouldBe(1);
    }

    [Test]
    public async Task The_same_checkout_sent_twice_creates_its_notifications_once()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 5);
        var customer = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(customer, shirt.Id, 1);
        var body = new { idempotencyKey = Guid.NewGuid(), addressId = customer.AddressId, deliveryMethodId = delivery.Id };

        (await ShopAsync(HttpMethod.Post, "fashion", "/checkout", body, customer.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ShopAsync(HttpMethod.Post, "fashion", "/checkout", body, customer.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var notifications = await NotificationsAsync(shop.StoreId);
        notifications.Count(n => n.Channel == NotificationChannel.InApp).ShouldBe(1);
        notifications.Count(n => n.Channel == NotificationChannel.Email).ShouldBe(1);
    }

    [Test]
    public async Task The_customer_is_emailed_at_each_step_and_gets_an_sms_at_confirmation()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 5);
        var byEmail = await CustomerAsync("client@mail.tn");
        await AddToCartAsync(byEmail, shirt.Id, 1);
        var order = await PlaceAsync(byEmail, delivery.Id);
        await RunOutboxAsync();
        Factory.Messages.Clear();

        await MoveAsync(shop.Token, order.Number, "Pending", "Confirmed");
        await MoveAsync(shop.Token, order.Number, "Confirmed", "Preparing"); // no message for this step
        await MoveAsync(shop.Token, order.Number, "Preparing", "Shipped");
        await MoveAsync(shop.Token, order.Number, "Shipped", "Delivered");
        (await RunOutboxAsync()).ShouldBe(3);

        var emails = Sent("email");
        emails.ShouldAllBe(m => m.To == "client@mail.tn");
        emails.Select(m => m.Text.Split('\n')[0]).ShouldBe(new[]
        {
            "Votre commande #1001 est confirmée",
            "Votre commande #1001 est expédiée",
            "Votre commande #1001 est livrée",
        }, ignoreOrder: true);
        emails.Single(m => m.Text.StartsWith("Votre commande #1001 est confirmée", StringComparison.Ordinal))
            .Text.ShouldContain("57,000 TND");
        Sent("sms").ShouldBeEmpty(); // this customer signed up with an email only

        // A customer who signed up with a phone gets an SMS at confirmation, and the cancellation by email does not apply.
        var byPhone = await CustomerAsync(email: null, phone: "98 123 456");
        await AddToCartAsync(byPhone, shirt.Id, 1);
        var second = await PlaceAsync(byPhone, delivery.Id);
        await RunOutboxAsync();
        Factory.Messages.Clear();

        await MoveAsync(shop.Token, second.Number, "Pending", "Confirmed");
        await MoveAsync(shop.Token, second.Number, "Confirmed", "Cancelled");
        (await RunOutboxAsync()).ShouldBe(1);

        var sms = Sent("sms").Single();
        sms.Text.ShouldContain("#1002 est confirmée");
        sms.Text.ShouldContain("57,000 TND");
        Sent("email").ShouldBeEmpty();
    }

    [Test]
    public async Task A_refused_status_change_creates_no_notification()
    {
        var (shop, productId, _, order) = await OrderedAsync(stock: 5, quantity: 2);
        (await SendAsync(HttpMethod.Post, $"/api/v1/products/{productId}/stock-movements", shop.Token,
                new { type = "Adjustment", quantity = 1, reason = "Inventaire" }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var before = (await NotificationsAsync(shop.StoreId)).Count;

        (await ChangeStatusAsync(shop.Token, order.Number, "Pending", "Confirmed")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await NotificationsAsync(shop.StoreId)).Count.ShouldBe(before);
    }

    // ─── Outbox: retries, failures, shops ────────────────────────────────────────────────────────────

    [Test]
    public async Task A_failed_send_is_retried_later_and_then_sent()
    {
        var (shop, _, _, _) = await OrderedAsync();
        Factory.Messages.Clear();

        Factory.Messages.FailNext(1);
        (await RunOutboxAsync()).ShouldBe(1);
        var email = (await NotificationsAsync(shop.StoreId)).Single(n => n.Channel == NotificationChannel.Email);
        email.ShouldSatisfyAllConditions(
            n => n.Status.ShouldBe(NotificationStatus.Pending),
            n => n.Attempts.ShouldBe(1),
            n => n.LastError.ShouldNotBeNull().ShouldContain("indisponible"),
            n => n.NextAttemptAt.ShouldNotBeNull());
        Sent("email").ShouldBeEmpty();

        // Not due yet: nothing happens. One minute later it is sent, once.
        (await RunOutboxAsync()).ShouldBe(0);
        Factory.Clock.Now = Factory.Clock.Now.AddMinutes(1).AddSeconds(1);
        (await RunOutboxAsync()).ShouldBe(1);
        (await RunOutboxAsync()).ShouldBe(0);

        Sent("email").Count.ShouldBe(1);
        (await NotificationsAsync(shop.StoreId)).Single(n => n.Id == email.Id).ShouldSatisfyAllConditions(
            n => n.Status.ShouldBe(NotificationStatus.Sent),
            n => n.Attempts.ShouldBe(2),
            n => n.SentAt.ShouldNotBeNull(),
            n => n.LastError.ShouldBeNull());
    }

    [Test]
    public async Task A_message_is_marked_failed_after_five_attempts_and_never_retried_again()
    {
        var (shop, _, _, _) = await OrderedAsync();
        Factory.Messages.Clear();

        // A provider that stays down. (No API call after this point: the test clock moves forward.)
        Factory.Messages.FailNext(Notification.MaxAttempts);
        for (var attempt = 0; attempt < Notification.MaxAttempts; attempt++)
        {
            (await RunOutboxAsync()).ShouldBe(1);
            Factory.Clock.Now = Factory.Clock.Now.AddHours(2);
        }

        (await NotificationsAsync(shop.StoreId)).Single(n => n.Channel == NotificationChannel.Email).ShouldSatisfyAllConditions(
            n => n.Status.ShouldBe(NotificationStatus.Failed),
            n => n.Attempts.ShouldBe(Notification.MaxAttempts),
            n => n.NextAttemptAt.ShouldBeNull());
        (await RunOutboxAsync()).ShouldBe(0);
        Sent("email").ShouldBeEmpty();
    }

    [Test]
    public async Task The_outbox_sends_each_shops_messages_in_that_shop()
    {
        var (fashion, _, _, _) = await OrderedAsync(subdomain: "fashion");
        var (deco, _, _, _) = await OrderedAsync(subdomain: "deco");
        Factory.Messages.Clear();

        (await RunOutboxAsync()).ShouldBe(2);

        (await NotificationsAsync(fashion.StoreId)).Single(n => n.Channel == NotificationChannel.Email).Status.ShouldBe(NotificationStatus.Sent);
        (await NotificationsAsync(deco.StoreId)).Single(n => n.Channel == NotificationChannel.Email).Status.ShouldBe(NotificationStatus.Sent);
        Sent("email").Count.ShouldBe(2);
    }

    // ─── The bell ────────────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Each_staff_member_reads_and_marks_only_their_own_notifications()
    {
        var (shop, productId, customer, first) = await OrderedAsync(stock: 10, quantity: 1);
        var manager = await StaffTokenAsync(shop.StoreId, StoreRole.OrderManager); // joined after the first order
        await AddToCartAsync(customer, productId, 1);
        await PlaceAsync(customer, await FirstDeliveryMethodIdAsync(shop.StoreId));

        (await UnreadAsync(shop.Token)).ShouldBe(2);
        (await UnreadAsync(manager)).ShouldBe(1);
        var managerNotice = (await BellAsync(manager)).Items.Single();
        var ownerNotices = (await BellAsync(shop.Token)).Items;
        ownerNotices.Select(n => n.OrderNumber).ShouldBe(new int?[] { 1002, first.Number }); // newest first

        // Marking someone else's notification: not found, and nothing changes.
        (await SendAsync(HttpMethod.Post, $"{Path}/{managerNotice.Id}/read", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UnreadAsync(manager)).ShouldBe(1);

        (await SendAsync(HttpMethod.Post, $"{Path}/{ownerNotices[0].Id}/read", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Post, $"{Path}/{ownerNotices[0].Id}/read", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await UnreadAsync(shop.Token)).ShouldBe(1);
        (await BellAsync(shop.Token, "?unreadOnly=true")).Items.Single().OrderNumber.ShouldBe(first.Number);

        var all = await SendAsync(HttpMethod.Post, $"{Path}/read-all", shop.Token);
        all.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<UnreadNotificationsDto>(all)).Count.ShouldBe(1);
        (await UnreadAsync(shop.Token)).ShouldBe(0);
        (await UnreadAsync(manager)).ShouldBe(1); // the manager's notification is untouched
    }

    [Test]
    public async Task Another_shops_staff_never_see_or_mark_these_notifications()
    {
        var (fashion, _, _, _) = await OrderedAsync();
        var notice = (await BellAsync(fashion.Token)).Items.Single();
        var deco = await MerchantAsync("deco");

        (await BellAsync(deco.Token)).Items.ShouldBeEmpty();
        (await UnreadAsync(deco.Token)).ShouldBe(0);
        (await SendAsync(HttpMethod.Post, $"{Path}/{notice.Id}/read", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, $"{Path}/read-all", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await UnreadAsync(fashion.Token)).ShouldBe(1);

        (await SendAsync(HttpMethod.Get, Path, token: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<int> FirstDeliveryMethodIdAsync(int storeId)
    {
        await using var db = CreateContext(storeId);
        return await db.DeliveryMethods.Select(d => d.Id).FirstAsync();
    }
}
