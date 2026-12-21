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

    /// <summary>Members that count against the user limit: Active and Invited, the Owner included (D37). Disabled = free seat.</summary>
    public static Task<int> CountedMembersAsync(IApplicationDbContext context, CancellationToken cancellationToken) =>
        context.StoreMembers.CountAsync(
            m => m.Status == MemberStatus.Active || m.Status == MemberStatus.Invited, cancellationToken);

    /// <summary>
    /// Seats used (D37, D53): the counted members plus every staff invitation still pending and not expired at
    /// <paramref name="now"/> (a pending invitation reserves its seat; revoked, expired and accepted ones do not).
    /// </summary>
    public static async Task<int> SeatsUsedAsync(IApplicationDbContext context, DateTimeOffset now, CancellationToken cancellationToken) =>
        await CountedMembersAsync(context, cancellationToken)
        + await context.StaffInvitations.CountAsync(StaffInvitation.OpenAt(now), cancellationToken);

    public static async Task<SubscriptionUsageDto> UsageAsync(
        IApplicationDbContext context, Subscription? running, DateTimeOffset now, CancellationToken cancellationToken) =>
        new(
            await context.Products.CountAsync(cancellationToken),
            running?.ProductLimit,
            await SeatsUsedAsync(context, now, cancellationToken),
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
    /// Refuses a new seat (staff invitation sent or renewed, member re-enabled) when the running limit is reached
    /// (D37, D53: Owner + active members + pending invitations). Null limit = unlimited.
    /// </summary>
    public async Task EnsureCanAddMemberAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var limit = await UserLimitAsync(now, cancellationToken);

        if (limit is { } max && await SubscriptionRules.SeatsUsedAsync(_context, now, cancellationToken) >= max)
        {
            throw new DomainException(
                $"Votre offre permet {max} utilisateurs au maximum (propriétaire et invitations en attente compris). "
                + "Passez à une offre supérieure, ou annulez une invitation, pour en ajouter.");
        }
    }

    /// <summary>
    /// Re-checks the limit when an invitation is accepted (D53). The invitation already holds a seat, so only the
    /// members are counted: after a downgrade, the pending invitations above the new limit cannot be accepted, but
    /// nobody already in the team is removed.
    /// </summary>
    public async Task EnsureCanAcceptInvitationAsync(CancellationToken cancellationToken)
    {
        // Message written for the invited person (not the Owner): the shop cannot take new members right now.
        var running = await SubscriptionRules.RunningAsync(_context, _time.GetUtcNow(), cancellationToken)
                      ?? throw new DomainException(
                          "Cette boutique ne peut pas accueillir de nouveaux membres pour le moment. Contactez son propriétaire.");

        if (running.UserLimit is { } max && await SubscriptionRules.CountedMembersAsync(_context, cancellationToken) >= max)
        {
            throw new DomainException(
                "L'équipe de cette boutique a atteint la limite de son offre. Demandez au propriétaire de libérer une place.");
        }
    }

    private async Task<int?> UserLimitAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var running = await SubscriptionRules.RunningAsync(_context, now, cancellationToken)
                      ?? throw SubscriptionRules.SubscriptionInactive("ajouter des utilisateurs");
        return running.UserLimit;
    }
}
