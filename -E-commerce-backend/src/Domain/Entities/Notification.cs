using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A notification of a shop (spec §5 "notifications", D32). One row per recipient and channel:
/// - in-app: for a staff member (<see cref="RecipientUserId"/>), delivered when saved, then read or not;
/// - email / SMS: an outbox row (<see cref="Destination"/>), created in the same transaction as the change it announces
///   and sent later by a background worker, with retries.
/// <see cref="DedupeKey"/> is unique per shop: the same event never creates the same notification twice.
/// </summary>
public class Notification : BaseTenantEntity
{
    public const int TitleMaxLength = 200;
    public const int BodyMaxLength = 4000;
    public const int LinkMaxLength = 300;
    public const int DestinationMaxLength = 256;
    public const int DedupeKeyMaxLength = 200;
    public const int LastErrorMaxLength = 500;

    /// <summary>Attempts for an email / SMS before it is marked Failed.</summary>
    public const int MaxAttempts = 5;

    /// <summary>Wait before the next attempt, after the 1st, 2nd, 3rd, 4th failure.</summary>
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)];

    // Required by EF Core.
    private Notification()
    {
    }

    public NotificationChannel Channel { get; private set; }
    public NotificationType Type { get; private set; }
    public NotificationStatus Status { get; private set; }

    /// <summary>In-app: the staff member who sees it.</summary>
    public string? RecipientUserId { get; private set; }

    /// <summary>Email address or phone number (email / SMS).</summary>
    public string? Destination { get; private set; }

    public string Title { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;

    /// <summary>In-app: where clicking it leads in the dashboard (e.g. "/dashboard/orders/1001").</summary>
    public string? Link { get; private set; }

    /// <summary>The order it is about, if any.</summary>
    public int? OrderNumber { get; private set; }

    public string DedupeKey { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    public int Attempts { get; private set; }

    /// <summary>Email / SMS still Pending: not sent before this time.</summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

    /// <summary>Last failure (technical, no message content).</summary>
    public string? LastError { get; private set; }

    public bool IsRead => ReadAt is not null;

    public static Notification InApp(
        string recipientUserId, NotificationType type, string title, string body, string? link, int? orderNumber,
        string dedupeKey, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(recipientUserId))
        {
            throw new DomainException("Le destinataire de la notification est obligatoire.");
        }

        var notification = Create(NotificationChannel.InApp, type, title, body, link, orderNumber, dedupeKey, now);
        notification.RecipientUserId = recipientUserId;
        notification.Status = NotificationStatus.Sent;
        notification.SentAt = now;
        return notification;
    }

    public static Notification Email(
        string address, NotificationType type, string subject, string body, int? orderNumber, string dedupeKey, DateTimeOffset now) =>
        Outgoing(NotificationChannel.Email, address, type, subject, body, orderNumber, dedupeKey, now);

    public static Notification Sms(
        string phone, NotificationType type, string text, int? orderNumber, string dedupeKey, DateTimeOffset now) =>
        Outgoing(NotificationChannel.Sms, phone, type, "SMS", text, orderNumber, dedupeKey, now);

    /// <summary>The recipient opened it. Reading twice keeps the first time.</summary>
    public void MarkRead(DateTimeOffset now)
    {
        if (Channel != NotificationChannel.InApp)
        {
            throw new DomainException("Seules les notifications du tableau de bord se lisent.");
        }

        ReadAt ??= now;
    }

    /// <summary>The email / SMS was handed to the provider.</summary>
    public void MarkSent(DateTimeOffset now)
    {
        EnsurePendingOutgoing();
        Attempts++;
        Status = NotificationStatus.Sent;
        SentAt = now;
        NextAttemptAt = null;
        LastError = null;
    }

    /// <summary>An attempt failed: retried later (1 min, 5 min, 15 min, 1 h), then Failed after <see cref="MaxAttempts"/>.</summary>
    public void RecordFailure(string error, DateTimeOffset now)
    {
        EnsurePendingOutgoing();
        Attempts++;
        LastError = Truncate(string.IsNullOrWhiteSpace(error) ? "Erreur inconnue" : error.Trim(), LastErrorMaxLength);

        if (Attempts >= MaxAttempts)
        {
            Status = NotificationStatus.Failed;
            NextAttemptAt = null;
            return;
        }

        NextAttemptAt = now + RetryDelays[Math.Min(Attempts, RetryDelays.Length) - 1];
    }

    private static Notification Outgoing(
        NotificationChannel channel, string destination, NotificationType type, string title, string body, int? orderNumber,
        string dedupeKey, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(destination))
        {
            throw new DomainException("Le destinataire de la notification est obligatoire.");
        }

        var notification = Create(channel, type, title, body, link: null, orderNumber, dedupeKey, now);
        notification.Destination = Truncate(destination.Trim(), DestinationMaxLength);
        notification.Status = NotificationStatus.Pending;
        notification.NextAttemptAt = now;
        return notification;
    }

    private static Notification Create(
        NotificationChannel channel, NotificationType type, string title, string body, string? link, int? orderNumber,
        string dedupeKey, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
        {
            throw new DomainException("Une notification a un titre et un texte.");
        }

        if (string.IsNullOrWhiteSpace(dedupeKey) || dedupeKey.Length > DedupeKeyMaxLength)
        {
            throw new DomainException("Clé de notification invalide.");
        }

        return new Notification
        {
            Channel = channel,
            Type = type,
            Title = Truncate(title.Trim(), TitleMaxLength),
            Body = Truncate(body.Trim(), BodyMaxLength),
            Link = string.IsNullOrWhiteSpace(link) ? null : Truncate(link.Trim(), LinkMaxLength),
            OrderNumber = orderNumber,
            DedupeKey = dedupeKey,
            CreatedAt = now,
        };
    }

    private void EnsurePendingOutgoing()
    {
        if (Channel == NotificationChannel.InApp || Status != NotificationStatus.Pending)
        {
            throw new DomainException("Cette notification n'est pas en attente d'envoi.");
        }
    }

    private static string Truncate(string value, int max) => value.Length > max ? value[..max] : value;
}
