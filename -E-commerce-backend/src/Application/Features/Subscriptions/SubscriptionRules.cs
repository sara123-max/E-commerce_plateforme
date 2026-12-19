using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Subscriptions;

/// <summary>Reads of the CURRENT shop's subscription rows (tenant-filtered).</summary>
internal static class SubscriptionRules
{
    /// <summary>The running trial or paid period at <paramref name="now"/>, or null (D39). A paid period wins over a trial.</summary>
    public static Task<Subscription?> RunningAsync(IApplicationDbContext context, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Subscriptions
            .Where(Subscription.UsableAt(now))
            .OrderByDescending(s => s.PlanId != null)
            .ThenByDescending(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>A confirmed paid period that starts after <paramref name="now"/> (a renewal), or null.</summary>
    public static Task<Subscription?> NextAsync(IApplicationDbContext context, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Subscriptions
            .Where(s => s.Status == SubscriptionStatus.Active && s.StartsAt > now)
            .OrderBy(s => s.StartsAt)
            .FirstOrDefaultAsync(cancellationToken);

    public static Task<Subscription?> PendingAsync(IApplicationDbContext context, CancellationToken cancellationToken) =>
        context.Subscriptions.FirstOrDefaultAsync(s => s.Status == SubscriptionStatus.Pending, cancellationToken);

    /// <summary>Members that count against the user limit: Active and Invited, the Owner included (D37).</summary>
    public static Task<int> CountedMembersAsync(IApplicationDbContext context, CancellationToken cancellationToken) =>
        context.StoreMembers.CountAsync(
            m => m.Status == MemberStatus.Active || m.Status == MemberStatus.Invited, cancellationToken);

    public static async Task<SubscriptionUsageDto> UsageAsync(
        IApplicationDbContext context, Subscription? running, CancellationToken cancellationToken) =>
        new(
            await context.Products.CountAsync(cancellationToken),
            running?.ProductLimit,
            await CountedMembersAsync(context, cancellationToken),
            running?.UserLimit);

    public static DomainException SubscriptionInactive(string what) =>
        new($"Votre essai gratuit ou votre abonnement est terminé : choisissez un plan pour {what}.");
}

/// <summary>
/// Plan limits enforced by the backend (US-055, D37): the running trial / plan of the CURRENT shop decides.
/// Call these checks inside a transaction, after taking <see cref="ShopLock.Limits"/>, so two simultaneous creations
/// cannot both pass. Nothing is ever deleted when a shop is above its limit (downgrade): only new additions are refused.
/// </summary>
public sealed class PlanLimits
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _time;

    public PlanLimits(IApplicationDbContext context, TimeProvider time)
    {
        _context = context;
        _time = time;
    }

    /// <summary>Refuses a new product when the running limit is reached (trial: 100; plan: its copied limit; null = unlimited).</summary>
    public async Task EnsureCanAddProductAsync(CancellationToken cancellationToken)
    {
        var running = await SubscriptionRules.RunningAsync(_context, _time.GetUtcNow(), cancellationToken)
                      ?? throw SubscriptionRules.SubscriptionInactive("ajouter des produits");

        if (running.ProductLimit is not { } limit)
        {
            return;
        }

        if (await _context.Products.CountAsync(cancellationToken) >= limit)
        {
            throw new DomainException(
                $"Votre offre permet {limit} produits au maximum. Passez à une offre supérieure pour en ajouter.");
        }
    }

    /// <summary>
    /// Refuses a new staff member when the running limit is reached (D37: Active + Invited, Owner included). To be
    /// called by the staff invitation feature (US-010, D38).
    /// </summary>
    public async Task EnsureCanAddMemberAsync(CancellationToken cancellationToken)
    {
        var running = await SubscriptionRules.RunningAsync(_context, _time.GetUtcNow(), cancellationToken)
                      ?? throw SubscriptionRules.SubscriptionInactive("ajouter des utilisateurs");

        if (running.UserLimit is not { } limit)
        {
            return;
        }

        if (await SubscriptionRules.CountedMembersAsync(_context, cancellationToken) >= limit)
        {
            throw new DomainException(
                $"Votre offre permet {limit} utilisateurs au maximum (propriétaire compris). Passez à une offre supérieure pour en ajouter.");
        }
    }
}
