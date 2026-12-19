using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Admin;

/// <summary>One subscription row of any shop (Super Admin, US-061): billing period, amounts and dates.</summary>
public sealed record AdminSubscriptionDto(
    int Id,
    int StoreId,
    string StoreName,
    string StoreSubdomain,
    bool IsTrial,
    int? PlanId,
    string? PlanName,
    BillingPeriod? BillingPeriod,
    SubscriptionStatus Status,
    DateTimeOffset? TrialEndsAt,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    decimal? Price,
    decimal? AmountPaid,
    DateTimeOffset? RequestedAt,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? CancellationRequestedAt,
    DateTimeOffset? EndedAt);

/// <summary>A subscription with the people involved and the internal payment note (Super Admin only).</summary>
public sealed record AdminSubscriptionDetailsDto(
    AdminSubscriptionDto Subscription,
    int? MaxProducts,
    int? MaxUsers,
    string? RequestedBy,
    string? ConfirmedBy,
    string? CancellationRequestedBy,
    string? PaymentNote);

/// <summary>
/// Subscriptions of every shop (US-061). Filters: status, shop, plan, billing period, cancellation requested,
/// ending before a date (to call shops before their renewal). Pending requests are listed oldest first.
/// </summary>
public sealed record GetAdminSubscriptionsQuery(
    int? Page = null,
    int? PageSize = null,
    string? Search = null,
    SubscriptionStatus? Status = null,
    int? StoreId = null,
    int? PlanId = null,
    BillingPeriod? BillingPeriod = null,
    bool? CancellationRequested = null,
    DateTimeOffset? EndsBefore = null) : IRequest<PagedResult<AdminSubscriptionDto>>;

public sealed record GetAdminSubscriptionQuery(int Id) : IRequest<AdminSubscriptionDetailsDto>;

/// <summary>
/// The Super Admin confirms an offline payment (D2, US-056): the request becomes Active (D41).
/// <paramref name="AmountPaid"/>: the amount received; by default the price copied in the request.
/// </summary>
public sealed record ConfirmSubscriptionPaymentCommand(int Id, decimal? AmountPaid, string? Note) : IRequest<AdminSubscriptionDetailsDto>;

public sealed class GetAdminSubscriptionsQueryValidator : AbstractValidator<GetAdminSubscriptionsQuery>
{
    public GetAdminSubscriptionsQueryValidator()
    {
        RuleFor(q => q.Search).MaximumLength(100).WithMessage("La recherche est trop longue (100 caractères maximum).")
            .OverridePropertyName("search");
        RuleFor(q => q.Status).IsInEnum().OverridePropertyName("status");
        RuleFor(q => q.BillingPeriod).IsInEnum().OverridePropertyName("billingPeriod");
    }
}

public sealed class ConfirmSubscriptionPaymentCommandValidator : AbstractValidator<ConfirmSubscriptionPaymentCommand>
{
    public ConfirmSubscriptionPaymentCommandValidator()
    {
        RuleFor(c => c.AmountPaid)
            .GreaterThan(0).WithMessage("Le montant reçu doit être supérieur à 0.")
            .LessThanOrEqualTo(Plan.MaxPrice).WithMessage("Montant trop élevé.")
            .Must(a => a is null || decimal.Round(a.Value, 3) == a.Value).WithMessage("3 décimales au plus.")
            .When(c => c.AmountPaid is not null)
            .OverridePropertyName("amountPaid");
        RuleFor(c => c.Note).MaximumLength(Subscription.PaymentNoteMaxLength)
            .WithMessage("La note contient 500 caractères au plus.").OverridePropertyName("note");
    }
}

/// <summary>Super Admin reads (platform permission checked by the endpoint). Only the tenant filter is ignored, explicitly.</summary>
internal static class AdminSubscriptionQueries
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    public static IQueryable<Subscription> AllShops(IApplicationDbContext context) =>
        // Super Admin code path: every shop's subscriptions (CLAUDE.md §5).
        context.Subscriptions.IgnoreQueryFilters(TenantFilter).AsNoTracking();

    public static IQueryable<AdminSubscriptionDto> Project(IQueryable<Subscription> query) =>
        query.Select(s => new AdminSubscriptionDto(
            s.Id, s.StoreId, s.Store.Name, s.Store.Subdomain, s.PlanId == null, s.PlanId, s.PlanName, s.BillingPeriod, s.Status,
            s.TrialEndsAt, s.StartsAt, s.EndsAt, s.Price, s.AmountPaid, s.RequestedAt, s.ConfirmedAt, s.CancellationRequestedAt,
            s.EndedAt));
}

public sealed class GetAdminSubscriptionsQueryHandler : IRequestHandler<GetAdminSubscriptionsQuery, PagedResult<AdminSubscriptionDto>>
{
    private readonly IApplicationDbContext _context;

    public GetAdminSubscriptionsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<AdminSubscriptionDto>> Handle(GetAdminSubscriptionsQuery request, CancellationToken cancellationToken)
    {
        var query = AdminSubscriptionQueries.AllShops(_context);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(s => s.Store.Name.ToLower().Contains(term) || s.Store.Subdomain.Contains(term));
        }

        if (request.Status is { } status)
        {
            query = query.Where(s => s.Status == status);
        }

        if (request.StoreId is { } storeId)
        {
            query = query.Where(s => s.StoreId == storeId);
        }

        if (request.PlanId is { } planId)
        {
            query = query.Where(s => s.PlanId == planId);
        }

        if (request.BillingPeriod is { } period)
        {
            query = query.Where(s => s.BillingPeriod == period);
        }

        if (request.CancellationRequested is { } cancelling)
        {
            query = cancelling
                ? query.Where(s => s.CancellationRequestedAt != null)
                : query.Where(s => s.CancellationRequestedAt == null);
        }

        if (request.EndsBefore is { } endsBefore)
        {
            query = query.Where(s => (s.PlanId == null ? s.TrialEndsAt : s.EndsAt) < endsBefore);
        }

        // Requests waiting for a payment: the oldest first (first come, first served). Otherwise: newest rows first.
        query = request.Status == SubscriptionStatus.Pending
            ? query.OrderBy(s => s.RequestedAt).ThenBy(s => s.Id)
            : query.OrderByDescending(s => s.Id);

        return await AdminSubscriptionQueries.Project(query).ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);
    }
}

/// <summary>Reads one subscription of any shop with the names of the people involved.</summary>
public sealed class AdminSubscriptionReader
{
    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;

    public AdminSubscriptionReader(IApplicationDbContext context, IUserAccounts accounts)
    {
        _context = context;
        _accounts = accounts;
    }

    public async Task<AdminSubscriptionDetailsDto> ReadAsync(int id, CancellationToken cancellationToken)
    {
        var row = await AdminSubscriptionQueries.AllShops(_context).FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
                  ?? throw new ResourceNotFoundException("Cet abonnement est introuvable.");
        var dto = await AdminSubscriptionQueries.Project(AdminSubscriptionQueries.AllShops(_context).Where(s => s.Id == id))
            .FirstAsync(cancellationToken);

        var ids = new[] { row.RequestedByUserId, row.ConfirmedByUserId, row.CancellationRequestedByUserId }
            .OfType<string>().Distinct().ToList();
        var people = ids.Count == 0
            ? new Dictionary<string, AccountSummary>()
            : await _accounts.GetSummariesAsync(ids, cancellationToken);
        string? Name(string? userId) =>
            userId is not null && people.TryGetValue(userId, out var p) ? $"{p.FullName} ({p.Email ?? p.Phone})" : null;

        return new AdminSubscriptionDetailsDto(
            dto, row.ProductLimit, row.UserLimit, Name(row.RequestedByUserId), Name(row.ConfirmedByUserId),
            Name(row.CancellationRequestedByUserId), row.PaymentNote);
    }
}

public sealed class GetAdminSubscriptionQueryHandler : IRequestHandler<GetAdminSubscriptionQuery, AdminSubscriptionDetailsDto>
{
    private readonly AdminSubscriptionReader _reader;

    public GetAdminSubscriptionQueryHandler(AdminSubscriptionReader reader)
    {
        _reader = reader;
    }

    public Task<AdminSubscriptionDetailsDto> Handle(GetAdminSubscriptionQuery request, CancellationToken cancellationToken) =>
        _reader.ReadAsync(request.Id, cancellationToken);
}

/// <summary>
/// Offline payment confirmation (D2, D41). The subscription's shop is read first (Super Admin path), then set as the
/// current tenant: every following read and write goes through the normal tenant filter and save rules. The whole change
/// runs in one transaction under the shop's subscription lock: a second confirmation of the same request finds it
/// already Active and gets 409; any failure rolls everything back (the running period is untouched).
/// </summary>
public sealed class ConfirmSubscriptionPaymentCommandHandler : IRequestHandler<ConfirmSubscriptionPaymentCommand, AdminSubscriptionDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly IUserAccounts _accounts;
    private readonly TimeProvider _time;
    private readonly AuditTrail _audit;
    private readonly SubscriptionNotifier _notifier;
    private readonly AdminSubscriptionReader _reader;

    public ConfirmSubscriptionPaymentCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUser user, IUserAccounts accounts, TimeProvider time,
        AuditTrail audit, SubscriptionNotifier notifier, AdminSubscriptionReader reader)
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

    public async Task<AdminSubscriptionDetailsDto> Handle(ConfirmSubscriptionPaymentCommand request, CancellationToken cancellationToken)
    {
        var adminId = _user.Id ?? throw new AuthenticationFailedException("Session invalide. Veuillez vous reconnecter.");
        var account = await _accounts.GetAccountAsync(adminId, cancellationToken);

        var storeId = await AdminSubscriptionQueries.AllShops(_context)
                          .Where(s => s.Id == request.Id)
                          .Select(s => (int?)s.StoreId)
                          .FirstOrDefaultAsync(cancellationToken)
                      ?? throw new ResourceNotFoundException("Cet abonnement est introuvable.");

        // Server-verified shop id (read from the subscription itself, after the platform permission check).
        _tenant.SetStore(storeId);

        await _context.ExecuteInTransactionAsync(async () =>
        {
            await _context.AcquireShopLockAsync(ShopLock.Subscription, cancellationToken);
            var now = _time.GetUtcNow();

            var subscription = await _context.Subscriptions.FirstAsync(s => s.Id == request.Id, cancellationToken);
            if (subscription.Status != SubscriptionStatus.Pending)
            {
                throw new ConflictException("Ce paiement a déjà été confirmé, ou la demande a été retirée. Rechargez la page.");
            }

            var running = await SubscriptionRules.RunningAsync(_context, now, cancellationToken);
            var startsAt = now;
            if (running is { IsTrial: true })
            {
                running.EndTrialEarly(now);
            }
            else if (running is not null && running.PlanId == subscription.PlanId)
            {
                // Renewal of the same plan: the new period follows the running one, no day lost (D41).
                startsAt = running.EndsAt!.Value;
            }
            else if (running is not null)
            {
                // Another plan: it starts now and the running period stops (no proration, no refund — D41).
                running.EndForPlanChange(now);
            }

            var amount = request.AmountPaid ?? subscription.Price
                         ?? throw new ConflictException("Le prix de cette demande est inconnu : indiquez le montant reçu.");
            subscription.ConfirmPayment(adminId, startsAt, now, amount, request.Note);

            await _notifier.AddActivationAsync(subscription, now, cancellationToken);
            _audit.Add(new AuditEntry(
                AuditActions.SubscriptionPaymentConfirmed, adminId, account?.Email ?? account?.Phone, IpAddress: null, storeId,
                nameof(Subscription), subscription.Id.ToString(CultureInfo.InvariantCulture),
                AuditTrail.Details(new
                {
                    plan = subscription.PlanName,
                    period = subscription.BillingPeriod?.ToString(),
                    subscription.StartsAt,
                    subscription.EndsAt,
                    amountPaid = subscription.AmountPaid,
                    replaced = running?.Id,
                }),
                OldValues: AuditTrail.Details(new { status = SubscriptionStatus.Pending.ToString() })));

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

        return await _reader.ReadAsync(request.Id, cancellationToken);
    }
}
