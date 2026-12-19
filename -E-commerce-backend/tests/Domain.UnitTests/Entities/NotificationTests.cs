using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

/// <summary>Notification rules (D32): in-app read once, outbox retries 1 min / 5 min / 15 min / 1 h, then Failed.</summary>
public class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    private static Notification Email() =>
        Notification.Email("shop@mail.tn", NotificationType.NewOrder, "Nouvelle commande #1001", "Texte", 1001, "order:1001:new:email", Now);

    [Test]
    public void An_in_app_notification_is_delivered_at_once_and_read_only_once()
    {
        var notice = Notification.InApp("user-1", NotificationType.NewOrder, "Titre", "Texte", "/dashboard/orders/1001", 1001, "k", Now);

        notice.ShouldSatisfyAllConditions(
            n => n.Status.ShouldBe(NotificationStatus.Sent),
            n => n.SentAt.ShouldBe(Now),
            n => n.IsRead.ShouldBeFalse(),
            n => n.NextAttemptAt.ShouldBeNull());

        notice.MarkRead(Now.AddMinutes(1));
        notice.MarkRead(Now.AddMinutes(9));
        notice.ReadAt.ShouldBe(Now.AddMinutes(1));
        Should.Throw<DomainException>(() => notice.MarkSent(Now));
    }

    [Test]
    public void An_email_waits_in_the_outbox_and_cannot_be_read()
    {
        var email = Email();

        email.ShouldSatisfyAllConditions(
            n => n.Status.ShouldBe(NotificationStatus.Pending),
            n => n.NextAttemptAt.ShouldBe(Now),
            n => n.Destination.ShouldBe("shop@mail.tn"),
            n => n.Attempts.ShouldBe(0));
        Should.Throw<DomainException>(() => email.MarkRead(Now));
    }

    [Test]
    public void Failures_are_retried_later_and_the_fifth_one_is_final()
    {
        var email = Email();
        var expectedDelays = new[] { TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1) };

        foreach (var delay in expectedDelays)
        {
            email.RecordFailure("Fournisseur indisponible", Now);
            email.Status.ShouldBe(NotificationStatus.Pending);
            email.NextAttemptAt.ShouldBe(Now + delay);
        }

        email.RecordFailure("Fournisseur indisponible", Now);

        email.ShouldSatisfyAllConditions(
            n => n.Status.ShouldBe(NotificationStatus.Failed),
            n => n.Attempts.ShouldBe(Notification.MaxAttempts),
            n => n.NextAttemptAt.ShouldBeNull(),
            n => n.LastError.ShouldBe("Fournisseur indisponible"));
        Should.Throw<DomainException>(() => email.MarkSent(Now));
    }

    [Test]
    public void A_sent_message_is_not_sent_again()
    {
        var email = Email();
        email.RecordFailure("x", Now);

        email.MarkSent(Now.AddMinutes(2));

        email.ShouldSatisfyAllConditions(
            n => n.Status.ShouldBe(NotificationStatus.Sent),
            n => n.Attempts.ShouldBe(2),
            n => n.LastError.ShouldBeNull(),
            n => n.NextAttemptAt.ShouldBeNull());
        Should.Throw<DomainException>(() => email.MarkSent(Now));
    }

    [Test]
    public void A_notification_needs_a_recipient_a_text_and_a_key()
    {
        Should.Throw<DomainException>(() => Notification.InApp(" ", NotificationType.NewOrder, "T", "B", null, null, "k", Now));
        Should.Throw<DomainException>(() => Notification.Sms("", NotificationType.OrderConfirmed, "B", null, "k", Now));
        Should.Throw<DomainException>(() => Notification.Email("a@b.tn", NotificationType.NewOrder, "T", " ", null, "k", Now));
        Should.Throw<DomainException>(() => Notification.Email("a@b.tn", NotificationType.NewOrder, "T", "B", null, "", Now));
    }
}
