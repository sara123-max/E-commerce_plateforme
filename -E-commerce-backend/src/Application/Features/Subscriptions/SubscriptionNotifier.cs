using System.Globalization;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Notifications;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Subscriptions;

/// <summary>
/// Notifications about the CURRENT shop's subscription, for its Owner: one in-app notification and one email
/// (when the Owner has an email). Like <see cref="OrderNotifier"/>, it only ADDS rows: the caller saves them in the same
/// transaction as the change (outbox, D32); the email is sent later by the background worker.
/// The dedupe key makes a repeated run harmless (one notification per event).
/// </summary>
public sealed class SubscriptionNotifier
{
    /// <summary>Dashboard page of the subscription (in-app link).</summary>
    public const string Link = "/dashboard/subscription";

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly ITenantContext _tenant;

    public SubscriptionNotifier(IApplicationDbContext context, IUserAccounts accounts, ITenantContext tenant)
    {
        _context = context;
        _accounts = accounts;
        _tenant = tenant;
    }

    public Task AddReminderAsync(Subscription subscription, SubscriptionReminder reminder, DateTimeOffset now, CancellationToken cancellationToken) =>
        AddAsync(
            subscription.IsTrial ? NotificationType.TrialEnding : NotificationType.SubscriptionEnding,
            subscription.IsTrial ? "Votre essai gratuit se termine bientôt" : "Votre abonnement arrive à échéance",
            zone => Task.FromResult(subscription.IsTrial
                ? $"Votre essai gratuit de 14 jours se termine le {Day(subscription.TrialEndsAt!.Value, zone)}. " +
                  "Choisissez un plan pour garder votre boutique ouverte : après cette date, la boutique sera en lecture seule " +
                  "et votre site public fermé. Vos données sont conservées."
                : $"Votre abonnement {subscription.PlanName} se termine le {Day(subscription.EndsAt!.Value, zone)}. " +
                  "Demandez son renouvellement depuis votre tableau de bord ; il sera activé dès la confirmation de votre paiement."),
            $"subscription:{subscription.Id}:reminder:{(reminder == SubscriptionReminder.Final ? "final" : "first")}",
            now,
            cancellationToken);

    public Task AddCancellationAsync(Subscription subscription, DateTimeOffset now, CancellationToken cancellationToken) =>
        AddAsync(
            NotificationType.SubscriptionCancellation,
            "Résiliation de votre abonnement enregistrée",
            zone => Task.FromResult(
                $"Nous avons bien reçu la résiliation de votre abonnement {subscription.PlanName}. " +
                $"Il reste actif jusqu'au {Day(subscription.EndsAt!.Value, zone)} ; ensuite votre boutique passera en lecture seule " +
                "et votre site public sera fermé. Vos données sont conservées."),
            $"subscription:{subscription.Id}:cancellation",
            now,
            cancellationToken);

    public Task AddActivationAsync(Subscription subscription, DateTimeOffset now, CancellationToken cancellationToken) =>
        AddAsync(
            NotificationType.SubscriptionActivated,
            "Votre abonnement est confirmé",
            zone => Task.FromResult(
                $"Votre paiement a été confirmé : abonnement {subscription.PlanName} " +
                $"({(subscription.BillingPeriod == BillingPeriod.Yearly ? "annuel" : "mensuel")}) " +
                $"du {Day(subscription.StartsAt!.Value, zone)} au {Day(subscription.EndsAt!.Value, zone)}. Merci !"),
            $"subscription:{subscription.Id}:activated",
            now,
            cancellationToken);

    private async Task AddAsync(
        NotificationType type, string title, Func<TimeZoneInfo, Task<string>> body, string dedupeKey, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Tenant-filtered: the Owner of THIS shop.
        var ownerId = await _context.StoreMembers
            .Where(m => m.Role == StoreRole.Owner && m.Status == MemberStatus.Active)
            .Select(m => m.UserId)
            .FirstOrDefaultAsync(cancellationToken);
        if (ownerId is null)
        {
            return;
        }

        var zone = await OrderDates.ShopTimeZoneAsync(_context, _tenant.RequiredStoreId, cancellationToken);
        var text = await body(zone);

        _context.Notifications.Add(Notification.InApp(ownerId, type, title, text, Link, orderNumber: null, $"{dedupeKey}:inapp", now));

        var email = (await _accounts.GetAccountAsync(ownerId, cancellationToken))?.Email;
        if (!string.IsNullOrWhiteSpace(email))
        {
            _context.Notifications.Add(Notification.Email(email, type, $"{title} — TUNIshop", text, orderNumber: null, $"{dedupeKey}:email", now));
        }
    }

    /// <summary>"19/12/2026" in the shop's time zone.</summary>
    private static string Day(DateTimeOffset moment, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(moment, zone).ToString("dd/MM/yyyy", French);
}
