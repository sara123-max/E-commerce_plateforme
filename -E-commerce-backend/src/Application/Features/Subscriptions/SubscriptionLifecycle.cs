using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Subscriptions;

/// <summary>
/// The hourly subscription task (D44), run by a background worker, never by a request:
/// 1. <see cref="ShopsToCheckAsync"/> lists the shops with a trial or paid period that is ending or ended
///    (the only platform-level read, ids only);
/// 2. each shop is then processed in its own scope with that shop as the current tenant (normal filter and save rules):
///    ended periods are closed (Expired, or Cancelled after a cancellation), and the reminders that are due are added
///    (in-app + email to the Owner, through the notification outbox).
/// Access does not depend on this task: the dates decide (<see cref="Subscription.UsableAt"/>), so a late run never lets
/// a shop work longer. Running it twice is harmless (statuses already closed, reminders already marked, unique dedupe keys).
/// </summary>
public sealed class SubscriptionLifecycle
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _time;
    private readonly SubscriptionNotifier _notifier;
    private readonly AuditTrail _audit;
    private readonly ITenantContext _tenant;

    public SubscriptionLifecycle(
        IApplicationDbContext context, TimeProvider time, SubscriptionNotifier notifier, AuditTrail audit, ITenantContext tenant)
    {
        _context = context;
        _time = time;
        _notifier = notifier;
        _audit = audit;
        _tenant = tenant;
    }

    /// <summary>Shops with a trial or paid period ending within 7 days, or already ended but not closed (ids only).</summary>
    public async Task<IReadOnlyList<int>> ShopsToCheckAsync(CancellationToken cancellationToken)
    {
        var horizon = _time.GetUtcNow() + Subscription.PaidFirstReminder;

        // Background task (no user, no shop): only the tenant filter is ignored, explicitly, to find the shops to process.
        return await _context.Subscriptions
            .IgnoreQueryFilters(TenantFilter)
            .Where(s => (s.Status == SubscriptionStatus.Trial && s.TrialEndsAt <= horizon)
                        || (s.Status == SubscriptionStatus.Active && s.EndsAt <= horizon))
            .Select(s => s.StoreId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Closes the ended periods and adds the due reminders of the CURRENT shop. Returns the number of changes.</summary>
    public async Task<int> ProcessCurrentShopAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var storeId = _tenant.RequiredStoreId;

        // Tenant-filtered: this shop's trial and paid rows only.
        var rows = await _context.Subscriptions
            .Where(s => s.Status == SubscriptionStatus.Trial || s.Status == SubscriptionStatus.Active)
            .ToListAsync(cancellationToken);

        // A renewal already confirmed: no "your subscription ends" reminder for the running period.
        var hasNext = rows.Any(s => s.Status == SubscriptionStatus.Active && s.StartsAt > now);

        var changes = 0;
        foreach (var subscription in rows)
        {
            var before = subscription.Status;
            if (subscription.CloseIfEnded(now))
            {
                _audit.Add(new AuditEntry(
                    AuditActions.SubscriptionEnded, UserId: null, UserName: "system", IpAddress: null, storeId,
                    nameof(Subscription), subscription.Id.ToString(CultureInfo.InvariantCulture),
                    AuditTrail.Details(new { status = subscription.Status.ToString(), plan = subscription.PlanName ?? "Essai gratuit" }),
                    OldValues: AuditTrail.Details(new { status = before.ToString() })));
                changes++;
                continue;
            }

            if (!subscription.IsTrial && hasNext)
            {
                continue;
            }

            var reminder = subscription.DueReminder(now);
            if (reminder == SubscriptionReminder.None)
            {
                continue;
            }

            await _notifier.AddReminderAsync(subscription, reminder, now, cancellationToken);
            subscription.MarkReminderSent(reminder, now);
            changes++;
        }

        if (changes > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return changes;
    }
}
