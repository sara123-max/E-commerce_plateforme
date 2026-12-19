using System.Net;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Admin;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Subscription lifecycle through the API (US-056…058, US-078, D39–D46): trial, request, offline payment confirmed by the
/// Super Admin, renewal, plan change, cancellation, the hourly task, duplicates and concurrency.
/// </summary>
public class SubscriptionsApiTests : SaasApiTestBase
{
    [Test]
    public async Task A_new_shop_has_one_14_day_trial_with_the_trial_limits()
    {
        var shop = await MerchantAsync("fashion");

        var state = await CurrentAsync(shop.Token);

        state.Current.ShouldNotBeNull().ShouldSatisfyAllConditions(
            c => c.IsTrial.ShouldBeTrue(),
            c => c.Status.ShouldBe(SubscriptionStatus.Trial),
            c => c.TrialEndsAt.ShouldNotBeNull().ShouldBe(Factory.Clock.Now.AddDays(14), TimeSpan.FromMinutes(1)),
            c => c.MaxProducts.ShouldBe(TrialPolicy.MaxProducts),
            c => c.MaxUsers.ShouldBe(TrialPolicy.MaxUsers));
        state.ShouldSatisfyAllConditions(
            s => s.Access.ShouldBe(ShopAccess.Full),
            s => s.Usage.Users.ShouldBe(1), // the Owner counts (D37)
            s => s.Usage.Products.ShouldBe(0),
            s => s.CanRequest.ShouldBeTrue(),
            s => s.CanCancel.ShouldBeFalse());
        (await SubscriptionsOfAsync(shop.StoreId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_shop_cannot_get_a_second_trial()
    {
        var shop = await MerchantAsync("fashion");

        await using var db = CreateContext(shop.StoreId);
        db.Subscriptions.Add(Subscription.StartTrial(DateTimeOffset.UtcNow));

        // D46: the filtered unique index allows one trial row per shop.
        await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [TestCase("Monthly", 1)]
    [TestCase("Yearly", 12)]
    public async Task Choosing_a_plan_waits_for_the_payment_then_the_super_admin_activates_it(string period, int months)
    {
        var business = await BusinessAsync();
        var shop = await MerchantAsync("fashion");

        var request = await RequestPlanAsync(shop.Token, business, period);
        request.StatusCode.ShouldBe(HttpStatusCode.OK, await request.Content.ReadAsStringAsync());
        var state = await ReadAsync<CurrentSubscriptionDto>(request);
        // The trial keeps running while the payment is checked (D41).
        state.Current.ShouldNotBeNull().IsTrial.ShouldBeTrue();
        var pending = state.Pending.ShouldNotBeNull();
        pending.ShouldSatisfyAllConditions(
            p => p.Status.ShouldBe(SubscriptionStatus.Pending),
            p => p.PlanName.ShouldBe("Business"),
            p => p.Price.ShouldBe(period == "Yearly" ? 3000m : 300m));
        // ... and the storefront stays open (a pending request never closes the shop).
        (await ShopAsync(HttpMethod.Get, "fashion", "/products")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var admin = await AdminTokenAsync();
        var confirm = await ConfirmAsync(pending.Id, admin, note: "Virement reçu, réf. 42");
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK, await confirm.Content.ReadAsStringAsync());
        var paid = await ReadAsync<AdminSubscriptionDetailsDto>(confirm);
        paid.Subscription.ShouldSatisfyAllConditions(
            s => s.Status.ShouldBe(SubscriptionStatus.Active),
            s => s.AmountPaid.ShouldBe(period == "Yearly" ? 3000m : 300m),
            s => s.ConfirmedAt.ShouldNotBeNull(),
            s => s.EndsAt.ShouldBe(s.StartsAt!.Value.AddMonths(months)));
        paid.ConfirmedBy.ShouldNotBeNull().ShouldContain(AdminEmail);
        paid.PaymentNote.ShouldBe("Virement reçu, réf. 42");

        var after = await CurrentAsync(shop.Token);
        after.Current.ShouldNotBeNull().ShouldSatisfyAllConditions(
            c => c.IsTrial.ShouldBeFalse(),
            c => c.PlanName.ShouldBe("Business"),
            c => c.MaxProducts.ShouldBe(1000));
        after.Pending.ShouldBeNull();
        after.CanCancel.ShouldBeTrue();

        // The trial ended when the plan was paid; the history keeps both rows.
        var rows = await SubscriptionsOfAsync(shop.StoreId);
        rows.Select(r => r.Status).ShouldBe(new[] { SubscriptionStatus.Expired, SubscriptionStatus.Active });

        // Audited with the administrator; the Owner is told (in-app + email).
        await using var db = CreateContext(shop.StoreId);
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == AuditActions.SubscriptionPaymentConfirmed);
        audit.ShouldSatisfyAllConditions(
            a => a.StoreId.ShouldBe(shop.StoreId),
            a => a.UserName.ShouldBe(AdminEmail),
            a => a.EntityId.ShouldBe(pending.Id.ToString()));
        (await db.Notifications.CountAsync(n => n.Type == NotificationType.SubscriptionActivated)).ShouldBe(2);
    }

    [Test]
    public async Task A_second_request_or_a_second_confirmation_is_refused()
    {
        var business = await BusinessAsync();
        var starter = await StarterAsync();
        var shop = await MerchantAsync("fashion");

        var first = await ReadAsync<CurrentSubscriptionDto>(await RequestPlanAsync(shop.Token, business));
        (await RequestPlanAsync(shop.Token, starter)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var admin = await AdminTokenAsync();
        (await ConfirmAsync(first.Pending!.Id, admin)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ConfirmAsync(first.Pending!.Id, admin)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await SubscriptionsOfAsync(shop.StoreId)).Count(s => s.Status == SubscriptionStatus.Active).ShouldBe(1);
    }

    [Test]
    public async Task Simultaneous_requests_and_confirmations_create_and_activate_only_one()
    {
        var business = await BusinessAsync();
        var shop = await MerchantAsync("fashion");

        var requests = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => RequestPlanAsync(shop.Token, business)));
        requests.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        requests.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(3);

        var pendingId = (await SubscriptionsOfAsync(shop.StoreId)).Single(s => s.Status == SubscriptionStatus.Pending).Id;
        var admin = await AdminTokenAsync();
        var confirmations = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => ConfirmAsync(pendingId, admin)));
        confirmations.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        confirmations.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(2);

        await using var db = CreateContext(shop.StoreId);
        (await db.AuditLogs.CountAsync(a => a.Action == AuditActions.SubscriptionPaymentConfirmed)).ShouldBe(1);
    }

    [Test]
    public async Task A_renewal_of_the_same_plan_starts_when_the_running_period_ends()
    {
        var business = await BusinessAsync();
        var shop = await MerchantAsync("fashion");
        var first = await PayAsync(shop, business);

        var renew = await SendAsync(HttpMethod.Post, "/api/v1/subscriptions/renew", shop.Token, new { billingPeriod = "Yearly" });
        renew.StatusCode.ShouldBe(HttpStatusCode.OK, await renew.Content.ReadAsStringAsync());
        var pending = (await ReadAsync<CurrentSubscriptionDto>(renew)).Pending.ShouldNotBeNull();
        pending.BillingPeriod.ShouldBe(BillingPeriod.Yearly);

        var confirmed = await ReadAsync<AdminSubscriptionDetailsDto>(await ConfirmAsync(pending.Id, await AdminTokenAsync()));

        confirmed.Subscription.StartsAt.ShouldBe(first.Subscription.EndsAt); // no day lost
        var state = await CurrentAsync(shop.Token);
        state.Current.ShouldNotBeNull().Id.ShouldBe(first.Subscription.Id);
        state.Next.ShouldNotBeNull().Id.ShouldBe(pending.Id);
        state.CanRequest.ShouldBeFalse(); // the next period is already paid
    }

    [Test]
    public async Task Another_plan_starts_at_confirmation_and_stops_the_running_period()
    {
        var starter = await StarterAsync();
        var enterprise = await EnterpriseAsync();
        var shop = await MerchantAsync("fashion");
        var first = await PayAsync(shop, starter);

        var second = await PayAsync(shop, enterprise);

        var rows = await SubscriptionsOfAsync(shop.StoreId);
        rows.Single(r => r.Id == first.Subscription.Id).Status.ShouldBe(SubscriptionStatus.Expired);
        var state = await CurrentAsync(shop.Token);
        state.Current.ShouldNotBeNull().Id.ShouldBe(second.Subscription.Id);
        state.Usage.MaxProducts.ShouldBeNull(); // Enterprise: unlimited
    }

    [Test]
    public async Task A_pending_request_can_be_withdrawn()
    {
        var shop = await MerchantAsync("fashion");
        await RequestPlanAsync(shop.Token, await StarterAsync());

        var withdrawn = await SendAsync(HttpMethod.Delete, "/api/v1/subscriptions/pending", shop.Token);

        withdrawn.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<CurrentSubscriptionDto>(withdrawn)).Pending.ShouldBeNull();
        (await SendAsync(HttpMethod.Delete, "/api/v1/subscriptions/pending", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_cancellation_keeps_the_shop_open_until_the_end_and_is_confirmed_by_email()
    {
        var shop = await MerchantAsync("fashion");
        var paid = await PayAsync(shop, await BusinessAsync());

        var cancel = await SendAsync(HttpMethod.Post, "/api/v1/subscriptions/cancel", shop.Token);
        cancel.StatusCode.ShouldBe(HttpStatusCode.OK, await cancel.Content.ReadAsStringAsync());
        var state = await ReadAsync<CurrentSubscriptionDto>(cancel);
        state.Current.ShouldNotBeNull().ShouldSatisfyAllConditions(
            c => c.Status.ShouldBe(SubscriptionStatus.Active),
            c => c.CancellationRequestedAt.ShouldNotBeNull());
        state.CanCancel.ShouldBeFalse();

        // Asking twice is refused; a new request is refused until the end.
        (await SendAsync(HttpMethod.Post, "/api/v1/subscriptions/cancel", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RequestPlanAsync(shop.Token, paid.Subscription.PlanId!.Value)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await using (var db = CreateContext(shop.StoreId))
        {
            var email = await db.Notifications.SingleAsync(n => n.Type == NotificationType.SubscriptionCancellation && n.Channel == NotificationChannel.Email);
            email.Destination.ShouldBe("owner@fashion.tn");
            (await db.AuditLogs.CountAsync(a => a.Action == AuditActions.SubscriptionCancellationRequested)).ShouldBe(1);
        }

        // Still open before the end; Cancelled (and read-only) after it.
        Factory.Clock.Now = paid.Subscription.EndsAt!.Value.AddHours(-1);
        (await CurrentAsync(shop.Token)).Access.ShouldBe(ShopAccess.Full);

        Factory.Clock.Now = paid.Subscription.EndsAt!.Value.AddHours(1);
        await RunSubscriptionTaskAsync();
        (await SubscriptionsOfAsync(shop.StoreId)).Single(s => s.Id == paid.Subscription.Id).Status.ShouldBe(SubscriptionStatus.Cancelled);
        (await CurrentAsync(shop.Token)).Access.ShouldBe(ShopAccess.ReadOnly);
    }

    [Test]
    public async Task A_trial_cannot_be_cancelled()
    {
        var shop = await MerchantAsync("fashion");

        (await SendAsync(HttpMethod.Post, "/api/v1/subscriptions/cancel", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_hourly_task_reminds_the_owner_before_the_trial_ends_then_closes_it()
    {
        var shop = await MerchantAsync("fashion");
        var start = Factory.Clock.Now;

        Factory.Clock.Now = start.AddDays(11.5); // 2.5 days left: first reminder
        await RunSubscriptionTaskAsync();
        await RunSubscriptionTaskAsync(); // a second run adds nothing

        await using (var db = CreateContext(shop.StoreId))
        {
            var reminders = await db.Notifications.Where(n => n.Type == NotificationType.TrialEnding).ToListAsync();
            reminders.Count.ShouldBe(2); // in-app + email to the Owner
            reminders.ShouldContain(n => n.Channel == NotificationChannel.Email && n.Destination == "owner@fashion.tn");
        }

        Factory.Clock.Now = start.AddDays(13.5); // last day: final reminder
        await RunSubscriptionTaskAsync();
        Factory.Clock.Now = start.AddDays(14.1); // over: closed
        await RunSubscriptionTaskAsync();

        await using (var db = CreateContext(shop.StoreId))
        {
            (await db.Notifications.CountAsync(n => n.Type == NotificationType.TrialEnding)).ShouldBe(4);
            (await db.Subscriptions.SingleAsync()).Status.ShouldBe(SubscriptionStatus.Expired);
            (await db.AuditLogs.CountAsync(a => a.Action == AuditActions.SubscriptionEnded)).ShouldBe(1);
        }
    }

    [Test]
    public async Task A_paid_period_is_reminded_7_days_before_unless_the_renewal_is_already_paid()
    {
        var business = await BusinessAsync();
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var fashionPaid = await PayAsync(fashion, business);
        await PayAsync(deco, business);
        // deco's next month is already paid.
        var renew = await ReadAsync<CurrentSubscriptionDto>(await SendAsync(HttpMethod.Post, "/api/v1/subscriptions/renew", deco.Token));
        (await ConfirmAsync(renew.Pending!.Id, await AdminTokenAsync())).StatusCode.ShouldBe(HttpStatusCode.OK);

        Factory.Clock.Now = fashionPaid.Subscription.EndsAt!.Value.AddDays(-6);
        await RunSubscriptionTaskAsync();

        await using (var db = CreateContext(fashion.StoreId))
        {
            (await db.Notifications.CountAsync(n => n.Type == NotificationType.SubscriptionEnding)).ShouldBe(2);
        }

        await using (var db = CreateContext(deco.StoreId))
        {
            (await db.Notifications.CountAsync(n => n.Type == NotificationType.SubscriptionEnding)).ShouldBe(0);
        }
    }

    [Test]
    public async Task A_failed_confirmation_changes_nothing()
    {
        var shop = await MerchantAsync("fashion");
        var request = await ReadAsync<CurrentSubscriptionDto>(await RequestPlanAsync(shop.Token, await BusinessAsync()));
        var pendingId = request.Pending!.Id;

        // A notification with the same key already exists: saving the confirmation fails at the very end.
        await using (var db = CreateContext(shop.StoreId))
        {
            var ownerId = await db.StoreMembers.Select(m => m.UserId).SingleAsync();
            db.Notifications.Add(Notification.InApp(
                ownerId, NotificationType.SubscriptionActivated, "x", "x", null, null, $"subscription:{pendingId}:activated:inapp", DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        (await ConfirmAsync(pendingId, await AdminTokenAsync())).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);

        // Rolled back: the trial still runs, the request still waits, nothing audited.
        var rows = await SubscriptionsOfAsync(shop.StoreId);
        rows.Select(r => r.Status).ShouldBe(new[] { SubscriptionStatus.Trial, SubscriptionStatus.Pending });
        await using var check = CreateContext(shop.StoreId);
        (await check.AuditLogs.AnyAsync(a => a.Action == AuditActions.SubscriptionPaymentConfirmed)).ShouldBeFalse();
    }

    [Test]
    public async Task Only_the_owner_changes_the_subscription_and_another_shop_cannot_touch_it()
    {
        var business = await BusinessAsync();
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var admin = await StaffTokenAsync(fashion.StoreId, StoreRole.Administrator);
        var products = await StaffTokenAsync(fashion.StoreId, StoreRole.ProductManager);

        // Every role reads the state; only the Owner changes it (D50).
        (await SendAsync(HttpMethod.Get, "/api/v1/subscriptions/current", products)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestPlanAsync(admin, business)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RequestPlanAsync(products, business)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // deco's Owner only ever sees and changes deco.
        await RequestPlanAsync(fashion.Token, business);
        (await CurrentAsync(deco.Token)).Pending.ShouldBeNull();
        (await SendAsync(HttpMethod.Delete, "/api/v1/subscriptions/pending", deco.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CurrentAsync(fashion.Token)).Pending.ShouldNotBeNull();

        // A merchant cannot confirm a payment, even their own.
        var pendingId = (await SubscriptionsOfAsync(fashion.StoreId)).Single(s => s.Status == SubscriptionStatus.Pending).Id;
        (await ConfirmAsync(pendingId, fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ConfirmAsync(pendingId, deco.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SubscriptionsOfAsync(fashion.StoreId)).Single(s => s.Id == pendingId).Status.ShouldBe(SubscriptionStatus.Pending);
    }

    [Test]
    public async Task A_deactivated_plan_cannot_be_chosen()
    {
        var old = await PlanAsync("Ancien", 50m, 500m, 10, 1, isActive: false);
        var shop = await MerchantAsync("fashion");

        var response = await RequestPlanAsync(shop.Token, old);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "planId")).ShouldNotBeEmpty();
    }
}
