using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Subscriptions;

// The merchant side of the subscription (US-056…058, US-078, D41–D44). Every read and write is limited to the
// CURRENT shop by the tenant filter; the shop comes from the verified membership, never from the request.
// Reading: subscription.read (every role). Changing: subscription.manage (Owner only), allowed even when the shop is
// read-only (D39). Changes run in a transaction under the shop's subscription lock, so duplicated or simultaneous
// requests are handled one after the other.

/// <summary>The shop's running period, next period, pending request, limits and usage.</summary>
public sealed record GetCurrentSubscriptionQuery : IRequest<CurrentSubscriptionDto>;

/// <summary>Every subscription row of the shop, newest first (history, US-061).</summary>
public sealed record GetSubscriptionHistoryQuery : IRequest<IReadOnlyList<SubscriptionDto>>;

/// <summary>The Owner chooses a plan and a billing period: a Pending request (D41).</summary>
public sealed record RequestSubscriptionCommand(int PlanId, BillingPeriod BillingPeriod) : IRequest<CurrentSubscriptionDto>;

/// <summary>The Owner renews the current (or last) paid plan; the billing period can change (US-057).</summary>
public sealed record RenewSubscriptionCommand(BillingPeriod? BillingPeriod) : IRequest<CurrentSubscriptionDto>;

/// <summary>The Owner withdraws the request that waits for its payment.</summary>
public sealed record WithdrawSubscriptionRequestCommand : IRequest<CurrentSubscriptionDto>;

/// <summary>The Owner cancels the running paid period, effective at its end (US-058, D43).</summary>
public sealed record CancelSubscriptionCommand : IRequest<CurrentSubscriptionDto>;

public sealed class RequestSubscriptionCommandValidator : AbstractValidator<RequestSubscriptionCommand>
{
    public RequestSubscriptionCommandValidator()
    {
        RuleFor(c => c.PlanId).GreaterThan(0).WithMessage("Choisissez un plan.").OverridePropertyName("planId");
        RuleFor(c => c.BillingPeriod).IsInEnum().WithMessage("Choisissez une facturation mensuelle ou annuelle.")
            .OverridePropertyName("billingPeriod");
    }
}

public sealed class RenewSubscriptionCommandValidator : AbstractValidator<RenewSubscriptionCommand>
{
    public RenewSubscriptionCommandValidator()
    {
        RuleFor(c => c.BillingPeriod).IsInEnum().When(c => c.BillingPeriod is not null)
            .WithMessage("Choisissez une facturation mensuelle ou annuelle.").OverridePropertyName("billingPeriod");
    }
}

/// <summary>Builds the merchant view of the CURRENT shop's subscription.</summary>
public sealed class MerchantSubscriptionReader
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _time;

    public MerchantSubscriptionReader(IApplicationDbContext context, TimeProvider time)
    {
        _context = context;
        _time = time;
    }

    public async Task<CurrentSubscriptionDto> CurrentAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var running = await SubscriptionRules.RunningAsync(_context, now, cancellationToken);
        var next = await SubscriptionRules.NextAsync(_context, now, cancellationToken);
        var pending = await SubscriptionRules.PendingAsync(_context, cancellationToken);
        var usage = await SubscriptionRules.UsageAsync(_context, running, now, cancellationToken);
        var hasPaid = await _context.Subscriptions.AnyAsync(s => s.PlanId != null && s.ConfirmedAt != null, cancellationToken);

        var runningPaid = running is { IsTrial: false };
        var cancelling = running?.IsCancellationRequested == true;

        return new CurrentSubscriptionDto(
            running is null ? null : SubscriptionDto.From(running),
            next is null ? null : SubscriptionDto.From(next),
            pending is null ? null : SubscriptionDto.From(pending),
            running is null ? ShopAccess.ReadOnly : ShopAccess.Full,
            usage,
            CanRequest: pending is null && next is null && !cancelling,
            CanRenew: pending is null && next is null && !cancelling && hasPaid,
            CanCancel: runningPaid && !cancelling && pending is null && next is null);
    }
}

public sealed class GetCurrentSubscriptionQueryHandler : IRequestHandler<GetCurrentSubscriptionQuery, CurrentSubscriptionDto>
{
    private readonly MerchantSubscriptionReader _reader;

    public GetCurrentSubscriptionQueryHandler(MerchantSubscriptionReader reader)
    {
        _reader = reader;
    }

    public Task<CurrentSubscriptionDto> Handle(GetCurrentSubscriptionQuery request, CancellationToken cancellationToken) =>
        _reader.CurrentAsync(cancellationToken);
}

public sealed class GetSubscriptionHistoryQueryHandler : IRequestHandler<GetSubscriptionHistoryQuery, IReadOnlyList<SubscriptionDto>>
{
    private readonly IApplicationDbContext _context;

    public GetSubscriptionHistoryQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<SubscriptionDto>> Handle(GetSubscriptionHistoryQuery request, CancellationToken cancellationToken)
    {
        // Tenant-filtered: this shop's rows only.
        var rows = await _context.Subscriptions.AsNoTracking()
            .OrderByDescending(s => s.Id)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(SubscriptionDto.From)];
    }
}

/// <summary>The commands of the Owner. One class: they share the transaction, the lock and the audit.</summary>
public sealed class MerchantSubscriptionCommandHandlers :
    IRequestHandler<RequestSubscriptionCommand, CurrentSubscriptionDto>,
    IRequestHandler<RenewSubscriptionCommand, CurrentSubscriptionDto>,
    IRequestHandler<WithdrawSubscriptionRequestCommand, CurrentSubscriptionDto>,
    IRequestHandler<CancelSubscriptionCommand, CurrentSubscriptionDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly IUserAccounts _accounts;
    private readonly TimeProvider _time;
    private readonly AuditTrail _audit;
    private readonly SubscriptionNotifier _notifier;
    private readonly MerchantSubscriptionReader _reader;

    public MerchantSubscriptionCommandHandlers(
        IApplicationDbContext context, ITenantContext tenant, IUser user, IUserAccounts accounts, TimeProvider time,
        AuditTrail audit, SubscriptionNotifier notifier, MerchantSubscriptionReader reader)
    {
        _context = context;
        _tenant = tenant;
        _user = user;
        _accounts = accounts;
        _time = time;
        _audit = audit;
        _notifier = notifier;
        _reader = reader;
    }

    public async Task<CurrentSubscriptionDto> Handle(RequestSubscriptionCommand request, CancellationToken cancellationToken)
    {
        await RunAsync(async now =>
        {
            var plan = await _context.Plans.FirstOrDefaultAsync(p => p.Id == request.PlanId, cancellationToken)
                       ?? throw FieldErrors.For("planId", "Ce plan est introuvable.");
            await AddRequestAsync(plan, request.BillingPeriod, now, renewal: false, cancellationToken);
        }, cancellationToken);

        return await _reader.CurrentAsync(cancellationToken);
    }

    public async Task<CurrentSubscriptionDto> Handle(RenewSubscriptionCommand request, CancellationToken cancellationToken)
    {
        await RunAsync(async now =>
        {
            // The running paid period, or else the last paid one (renewing after it expired is allowed).
            var last = await _context.Subscriptions
                           .Where(s => s.PlanId != null && s.ConfirmedAt != null)
                           .OrderByDescending(s => s.StartsAt)
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw new DomainException("Aucun abonnement payé à renouveler : choisissez un plan.");

            var plan = await _context.Plans.FirstAsync(p => p.Id == last.PlanId, cancellationToken);
            if (!plan.IsActive)
            {
                throw new DomainException("Votre plan n'est plus proposé : choisissez un autre plan.");
            }

            await AddRequestAsync(plan, request.BillingPeriod ?? last.BillingPeriod!.Value, now, renewal: true, cancellationToken);
        }, cancellationToken);

        return await _reader.CurrentAsync(cancellationToken);
    }

    public async Task<CurrentSubscriptionDto> Handle(WithdrawSubscriptionRequestCommand request, CancellationToken cancellationToken)
    {
        await RunAsync(async now =>
        {
            var pending = await SubscriptionRules.PendingAsync(_context, cancellationToken)
                          ?? throw new ResourceNotFoundException("Aucune demande d'abonnement n'est en attente.");

            pending.Withdraw(now);
            await AuditAsync(AuditActions.SubscriptionRequestWithdrawn, pending, new { pending.PlanName, pending.BillingPeriod }, cancellationToken);
        }, cancellationToken);

        return await _reader.CurrentAsync(cancellationToken);
    }

    public async Task<CurrentSubscriptionDto> Handle(CancelSubscriptionCommand request, CancellationToken cancellationToken)
    {
        await RunAsync(async now =>
        {
            var running = await SubscriptionRules.RunningAsync(_context, now, cancellationToken);
            if (running is null || running.IsTrial)
            {
                throw new DomainException("Seul un abonnement payé en cours peut être résilié.");
            }

            if (await SubscriptionRules.PendingAsync(_context, cancellationToken) is not null)
            {
                throw new DomainException("Une demande d'abonnement est en attente : retirez-la avant de résilier.");
            }

            if (await SubscriptionRules.NextAsync(_context, now, cancellationToken) is not null)
            {
                throw new DomainException("La période suivante est déjà payée : contactez TuniShop pour l'annuler.");
            }

            running.RequestCancellation(UserId(), now);
            await _notifier.AddCancellationAsync(running, now, cancellationToken);
            await AuditAsync(
                AuditActions.SubscriptionCancellationRequested, running, new { running.PlanName, effectiveAt = running.EndsAt },
                cancellationToken);
        }, cancellationToken);

        return await _reader.CurrentAsync(cancellationToken);
    }

    private async Task AddRequestAsync(Plan plan, BillingPeriod period, DateTimeOffset now, bool renewal, CancellationToken cancellationToken)
    {
        if (await SubscriptionRules.PendingAsync(_context, cancellationToken) is not null)
        {
            throw new ConflictException(
                "Une demande d'abonnement attend déjà la confirmation de son paiement. Retirez-la avant d'en faire une autre.");
        }

        if (await SubscriptionRules.NextAsync(_context, now, cancellationToken) is not null)
        {
            throw new DomainException(
                "Votre prochaine période est déjà payée : vous pourrez faire une nouvelle demande quand elle aura commencé.");
        }

        var running = await SubscriptionRules.RunningAsync(_context, now, cancellationToken);
        if (running?.IsCancellationRequested == true)
        {
            throw new DomainException(
                "Vous avez demandé la résiliation de votre abonnement : une nouvelle demande sera possible à sa fin.");
        }

        Subscription subscription;
        try
        {
            subscription = Subscription.Request(plan, period, UserId(), now);
        }
        catch (DomainException ex)
        {
            throw FieldErrors.For("planId", ex.Message);
        }

        _context.Subscriptions.Add(subscription);
        await AuditAsync(
            AuditActions.SubscriptionRequested, subscription,
            new { plan = plan.Name, period, price = subscription.Price, renewal }, cancellationToken);
    }

    /// <summary>Transaction + the shop's subscription lock; the unique "one pending request" index is the last guard.</summary>
    private async Task RunAsync(Func<DateTimeOffset, Task> change, CancellationToken cancellationToken)
    {
        try
        {
            await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AcquireShopLockAsync(ShopLock.Subscription, cancellationToken);
                await change(_time.GetUtcNow());
                await _context.SaveChangesAsync(cancellationToken);
                return true;
            }, cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Votre abonnement a changé entre-temps. Rechargez la page et réessayez.");
        }
    }

    private async Task AuditAsync(string action, Subscription subscription, object details, CancellationToken cancellationToken)
    {
        var userId = UserId();
        var account = await _accounts.GetAccountAsync(userId, cancellationToken);
        _audit.Add(new AuditEntry(
            action, userId, account?.Email ?? account?.Phone, IpAddress: null, _tenant.RequiredStoreId,
            EntityType: nameof(Subscription),
            // New rows have no id before SaveChanges; the details still name the plan and period.
            EntityId: subscription.Id == 0 ? null : subscription.Id.ToString(CultureInfo.InvariantCulture),
            NewValues: AuditTrail.Details(details)));
    }

    private string UserId() => _user.Id ?? throw new AuthenticationFailedException("Session invalide. Veuillez vous reconnecter.");
}
