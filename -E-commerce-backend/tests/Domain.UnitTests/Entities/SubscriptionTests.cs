using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

/// <summary>Subscription lifecycle (D2, D41–D46): trial, request, offline payment, renewal, cancellation, end, reminders.</summary>
public class SubscriptionTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 9, 0, 0, TimeSpan.Zero);

    private static Plan Business() => Plan.Create("Business", 300m, 3000m, 1000, 10, 2);

    private static Plan Enterprise() => Plan.Create("Enterprise", 400m, 4000m, null, null, 3);

    private static Subscription Paid(BillingPeriod period = BillingPeriod.Monthly, DateTimeOffset? startsAt = null)
    {
        var subscription = Subscription.Request(Business(), period, "owner-1", Now);
        subscription.ConfirmPayment("admin-1", startsAt ?? Now, Now, period == BillingPeriod.Yearly ? 3000m : 300m, null);
        return subscription;
    }

    [Test]
    public void A_trial_lasts_14_days_with_the_trial_limits()
    {
        var trial = Subscription.StartTrial(Now);

        trial.ShouldSatisfyAllConditions(
            t => t.Status.ShouldBe(SubscriptionStatus.Trial),
            t => t.IsTrial.ShouldBeTrue(),
            t => t.TrialEndsAt.ShouldBe(Now.AddDays(14)),
            t => t.ProductLimit.ShouldBe(TrialPolicy.MaxProducts),
            t => t.UserLimit.ShouldBe(TrialPolicy.MaxUsers));
        trial.IsUsable(Now.AddDays(13.9)).ShouldBeTrue();
        trial.IsUsable(Now.AddDays(14)).ShouldBeFalse();
    }

    [Test]
    public void A_request_copies_the_plan_and_waits_for_the_payment()
    {
        var request = Subscription.Request(Business(), BillingPeriod.Yearly, "owner-1", Now);

        request.ShouldSatisfyAllConditions(
            r => r.Status.ShouldBe(SubscriptionStatus.Pending),
            r => r.PlanName.ShouldBe("Business"),
            r => r.Price.ShouldBe(3000m),
            r => r.ProductLimit.ShouldBe(1000),
            r => r.UserLimit.ShouldBe(10),
            r => r.RequestedByUserId.ShouldBe("owner-1"),
            r => r.IsUsable(Now).ShouldBeFalse());
    }

    [Test]
    public void Changing_the_plan_later_does_not_change_the_copy()
    {
        var plan = Business();
        var request = Subscription.Request(plan, BillingPeriod.Monthly, "owner-1", Now);

        plan.Update("Business+", 350m, 3500m, 500, 5, 2);

        request.ShouldSatisfyAllConditions(
            r => r.PlanName.ShouldBe("Business"),
            r => r.Price.ShouldBe(300m),
            r => r.ProductLimit.ShouldBe(1000),
            r => r.UserLimit.ShouldBe(10));
    }

    [Test]
    public void A_deactivated_plan_cannot_be_requested()
    {
        var plan = Business();
        plan.SetActive(false);

        Should.Throw<DomainException>(() => Subscription.Request(plan, BillingPeriod.Monthly, "owner-1", Now));
    }

    [TestCase(BillingPeriod.Monthly, 2027, 2, 10)]
    [TestCase(BillingPeriod.Yearly, 2028, 1, 10)]
    public void A_confirmed_payment_opens_one_month_or_one_year(BillingPeriod period, int year, int month, int day)
    {
        var subscription = Paid(period);

        subscription.ShouldSatisfyAllConditions(
            s => s.Status.ShouldBe(SubscriptionStatus.Active),
            s => s.StartsAt.ShouldBe(Now),
            s => s.EndsAt.ShouldBe(new DateTimeOffset(year, month, day, 9, 0, 0, TimeSpan.Zero)),
            s => s.ConfirmedByUserId.ShouldBe("admin-1"),
            s => s.ConfirmedAt.ShouldBe(Now));
        subscription.IsUsable(Now).ShouldBeTrue();
    }

    [Test]
    public void A_renewal_starts_when_the_running_period_ends()
    {
        var renewal = Subscription.Request(Business(), BillingPeriod.Monthly, "owner-1", Now);
        renewal.ConfirmPayment("admin-1", startsAt: Now.AddDays(20), Now, 300m, "virement");

        renewal.IsUsable(Now).ShouldBeFalse(); // not started yet
        renewal.IsUsable(Now.AddDays(20)).ShouldBeTrue();
        renewal.EndsAt.ShouldBe(Now.AddDays(20).AddMonths(1));
        renewal.PaymentNote.ShouldBe("virement");
    }

    [Test]
    public void A_payment_cannot_be_confirmed_twice_or_without_a_request()
    {
        var subscription = Paid();

        Should.Throw<DomainException>(() => subscription.ConfirmPayment("admin-1", Now, Now, 300m, null));
        Should.Throw<DomainException>(() => Subscription.StartTrial(Now).ConfirmPayment("admin-1", Now, Now, 300m, null));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(1.0001)]
    public void The_amount_received_must_be_positive(decimal amount)
    {
        var request = Subscription.Request(Business(), BillingPeriod.Monthly, "owner-1", Now);

        Should.Throw<DomainException>(() => request.ConfirmPayment("admin-1", Now, Now, amount, null));
        request.Status.ShouldBe(SubscriptionStatus.Pending);
    }

    [Test]
    public void A_period_cannot_start_in_the_past()
    {
        var request = Subscription.Request(Business(), BillingPeriod.Monthly, "owner-1", Now);

        Should.Throw<DomainException>(() => request.ConfirmPayment("admin-1", Now.AddDays(-1), Now, 300m, null));
    }

    [Test]
    public void A_pending_request_can_be_withdrawn_once()
    {
        var request = Subscription.Request(Business(), BillingPeriod.Monthly, "owner-1", Now);

        request.Withdraw(Now);

        request.Status.ShouldBe(SubscriptionStatus.Cancelled);
        Should.Throw<DomainException>(() => request.Withdraw(Now));
    }

    [Test]
    public void A_cancellation_keeps_the_period_until_its_end_then_closes_it_as_cancelled()
    {
        var subscription = Paid();

        subscription.RequestCancellation("owner-1", Now.AddDays(3));

        subscription.ShouldSatisfyAllConditions(
            s => s.Status.ShouldBe(SubscriptionStatus.Active),
            s => s.CancellationRequestedAt.ShouldBe(Now.AddDays(3)),
            s => s.IsUsable(Now.AddDays(20)).ShouldBeTrue());
        Should.Throw<DomainException>(() => subscription.RequestCancellation("owner-1", Now.AddDays(4)));

        subscription.CloseIfEnded(Now.AddDays(20)).ShouldBeFalse();
        subscription.CloseIfEnded(subscription.EndsAt!.Value).ShouldBeTrue();
        subscription.Status.ShouldBe(SubscriptionStatus.Cancelled);
    }

    [Test]
    public void A_trial_cannot_be_cancelled()
    {
        Should.Throw<DomainException>(() => Subscription.StartTrial(Now).RequestCancellation("owner-1", Now));
    }

    [Test]
    public void Ended_periods_expire()
    {
        var trial = Subscription.StartTrial(Now);
        var paid = Paid();

        trial.CloseIfEnded(Now.AddDays(14)).ShouldBeTrue();
        paid.CloseIfEnded(paid.EndsAt!.Value.AddSeconds(1)).ShouldBeTrue();

        trial.Status.ShouldBe(SubscriptionStatus.Expired);
        paid.Status.ShouldBe(SubscriptionStatus.Expired);
        trial.CloseIfEnded(Now.AddDays(30)).ShouldBeFalse(); // already closed
    }

    [Test]
    public void A_plan_confirmed_during_the_trial_ends_it()
    {
        var trial = Subscription.StartTrial(Now);

        trial.EndTrialEarly(Now.AddDays(5));

        trial.Status.ShouldBe(SubscriptionStatus.Expired);
        trial.IsUsable(Now.AddDays(6)).ShouldBeFalse();
    }

    [Test]
    public void A_plan_change_stops_the_running_period()
    {
        var paid = Paid();

        paid.EndForPlanChange(Now.AddDays(10));

        paid.ShouldSatisfyAllConditions(
            p => p.Status.ShouldBe(SubscriptionStatus.Expired),
            p => p.EndsAt.ShouldBe(Now.AddDays(10)),
            p => p.IsUsable(Now.AddDays(11)).ShouldBeFalse());
    }

    [Test]
    public void Unlimited_plans_have_no_limit()
    {
        var subscription = Subscription.Request(Enterprise(), BillingPeriod.Monthly, "owner-1", Now);

        subscription.ProductLimit.ShouldBeNull();
        subscription.UserLimit.ShouldBeNull();
    }

    [Test]
    public void Trial_reminders_come_3_days_and_1_day_before_the_end_once_each()
    {
        var trial = Subscription.StartTrial(Now);

        trial.DueReminder(Now.AddDays(10)).ShouldBe(SubscriptionReminder.None);
        trial.DueReminder(Now.AddDays(11)).ShouldBe(SubscriptionReminder.First);
        trial.MarkReminderSent(SubscriptionReminder.First, Now.AddDays(11));
        trial.DueReminder(Now.AddDays(12)).ShouldBe(SubscriptionReminder.None);
        trial.DueReminder(Now.AddDays(13)).ShouldBe(SubscriptionReminder.Final);
        trial.MarkReminderSent(SubscriptionReminder.Final, Now.AddDays(13));
        trial.DueReminder(Now.AddDays(13.5)).ShouldBe(SubscriptionReminder.None);
    }

    [Test]
    public void Paid_reminders_come_7_days_before_and_only_the_last_one_when_late()
    {
        var paid = Paid();
        var end = paid.EndsAt!.Value;

        paid.DueReminder(end.AddDays(-8)).ShouldBe(SubscriptionReminder.None);
        paid.DueReminder(end.AddDays(-7)).ShouldBe(SubscriptionReminder.First);
        // Nothing was sent and the end is tomorrow: only the final reminder, which also counts as the first.
        paid.DueReminder(end.AddHours(-12)).ShouldBe(SubscriptionReminder.Final);
        paid.MarkReminderSent(SubscriptionReminder.Final, end.AddHours(-12));
        paid.FirstReminderSentAt.ShouldNotBeNull();
    }

    [Test]
    public void No_reminder_after_a_cancellation()
    {
        var paid = Paid();
        paid.RequestCancellation("owner-1", Now);

        paid.DueReminder(paid.EndsAt!.Value.AddHours(-2)).ShouldBe(SubscriptionReminder.None);
    }
}
