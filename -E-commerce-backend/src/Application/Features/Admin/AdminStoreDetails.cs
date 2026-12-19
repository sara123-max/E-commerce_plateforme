using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Admin;

/// <summary>The shop's Owner, as a contact for the offline payment (name and login contacts only).</summary>
public sealed record AdminStoreOwnerDto(string UserId, string FullName, string? Email, string? Phone);

/// <summary>What the shop uses (US-059 "resource usage"): counted from the database, never estimated.</summary>
public sealed record AdminStoreUsageDto(int Products, int? MaxProducts, int Users, int? MaxUsers, int Orders, int Customers);

/// <summary>The current suspension: when, by whom (name) and why (D40).</summary>
public sealed record AdminStoreSuspensionDto(DateTimeOffset SuspendedAt, string? SuspendedBy, string Reason);

/// <summary>One shop seen by the Super Admin: status, subscription (running, next, pending, history), usage.</summary>
public sealed record AdminStoreDetailsDto(
    int Id,
    string Name,
    string Subdomain,
    StoreStatus Status,
    DateTimeOffset Created,
    string? ContactEmail,
    string? ContactPhone,
    AdminStoreOwnerDto? Owner,
    AdminSubscriptionState SubscriptionState,
    SubscriptionDto? Current,
    SubscriptionDto? Next,
    SubscriptionDto? Pending,
    IReadOnlyList<SubscriptionDto> History,
    AdminStoreUsageDto Usage,
    AdminStoreSuspensionDto? Suspension);

public sealed record GetAdminStoreQuery(int StoreId) : IRequest<AdminStoreDetailsDto>;

/// <summary>Suspends a shop (US-060, D40). The reason is required and shown to the Super Admin only.</summary>
public sealed record SuspendStoreCommand(int StoreId, string Reason) : IRequest<AdminStoreDetailsDto>;

/// <summary>Reactivates a suspended shop. Its storefront opens only if its subscription also allows it (D39).</summary>
public sealed record ReactivateStoreCommand(int StoreId) : IRequest<AdminStoreDetailsDto>;

public sealed class SuspendStoreCommandValidator : AbstractValidator<SuspendStoreCommand>
{
    public SuspendStoreCommandValidator()
    {
        RuleFor(c => c.Reason)
            .NotEmpty().WithMessage("Indiquez le motif de la suspension.")
            .MaximumLength(Store.SuspensionReasonMaxLength).WithMessage("Le motif contient 500 caractères au plus.")
            .OverridePropertyName("reason");
    }
}

/// <summary>
/// Reads one shop for the Super Admin. The shop id comes from the URL and is accepted only because the caller passed the
/// platform permission; its tenant-owned rows are read with the tenant filter ignored explicitly (CLAUDE.md §5), and only
/// for this shop.
/// </summary>
public sealed class AdminStoreReader
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly TimeProvider _time;

    public AdminStoreReader(IApplicationDbContext context, IUserAccounts accounts, TimeProvider time)
    {
        _context = context;
        _accounts = accounts;
        _time = time;
    }

    public async Task<AdminStoreDetailsDto> ReadAsync(int storeId, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId, cancellationToken)
                    ?? throw new ResourceNotFoundException("Cette boutique est introuvable.");

        var history = await _context.Subscriptions.IgnoreQueryFilters(TenantFilter).AsNoTracking()
            .Where(s => s.StoreId == storeId)
            .OrderByDescending(s => s.Id)
            .ToListAsync(cancellationToken);

        var running = history.Where(s => s.IsUsable(now)).OrderByDescending(s => s.PlanId != null).ThenByDescending(s => s.Id).FirstOrDefault();
        var next = history.Where(s => s.Status == SubscriptionStatus.Active && s.StartsAt > now).OrderBy(s => s.StartsAt).FirstOrDefault();
        var pending = history.FirstOrDefault(s => s.Status == SubscriptionStatus.Pending);

        var members = _context.StoreMembers.IgnoreQueryFilters(TenantFilter).Where(m => m.StoreId == storeId);
        var ownerId = await members.Where(m => m.Role == StoreRole.Owner).Select(m => m.UserId).FirstOrDefaultAsync(cancellationToken);
        var usage = new AdminStoreUsageDto(
            await _context.Products.IgnoreQueryFilters(TenantFilter).CountAsync(p => p.StoreId == storeId, cancellationToken),
            running?.ProductLimit,
            await members.CountAsync(m => m.Status == MemberStatus.Active || m.Status == MemberStatus.Invited, cancellationToken),
            running?.UserLimit,
            await _context.Orders.IgnoreQueryFilters(TenantFilter).CountAsync(o => o.StoreId == storeId, cancellationToken),
            await _context.Customers.IgnoreQueryFilters(TenantFilter).CountAsync(c => c.StoreId == storeId, cancellationToken));

        var ids = new[] { ownerId, store.SuspendedByUserId }.OfType<string>().Distinct().ToList();
        var people = ids.Count == 0
            ? new Dictionary<string, AccountSummary>()
            : await _accounts.GetSummariesAsync(ids, cancellationToken);

        AdminStoreOwnerDto? owner = null;
        if (ownerId is not null && people.TryGetValue(ownerId, out var o))
        {
            owner = new AdminStoreOwnerDto(o.Id, o.FullName, o.Email, o.Phone);
        }

        AdminStoreSuspensionDto? suspension = null;
        if (store.SuspendedAt is { } suspendedAt)
        {
            var by = store.SuspendedByUserId is not null && people.TryGetValue(store.SuspendedByUserId, out var admin)
                ? admin.FullName
                : null;
            suspension = new AdminStoreSuspensionDto(suspendedAt, by, store.SuspensionReason ?? string.Empty);
        }

        return new AdminStoreDetailsDto(
            store.Id, store.Name, store.Subdomain, store.Status, store.Created, store.Email, store.Phone, owner,
            running is null ? AdminSubscriptionState.Expired
                : running.IsTrial ? AdminSubscriptionState.Trial : AdminSubscriptionState.Active,
            running is null ? null : SubscriptionDto.From(running),
            next is null ? null : SubscriptionDto.From(next),
            pending is null ? null : SubscriptionDto.From(pending),
            [.. history.Select(SubscriptionDto.From)],
            usage,
            suspension);
    }
}

public sealed class GetAdminStoreQueryHandler : IRequestHandler<GetAdminStoreQuery, AdminStoreDetailsDto>
{
    private readonly AdminStoreReader _reader;

    public GetAdminStoreQueryHandler(AdminStoreReader reader)
    {
        _reader = reader;
    }

    public Task<AdminStoreDetailsDto> Handle(GetAdminStoreQuery request, CancellationToken cancellationToken) =>
        _reader.ReadAsync(request.StoreId, cancellationToken);
}

/// <summary>Suspension and reactivation (US-060): Stores is a platform table; the audit line names the shop.</summary>
public sealed class StoreStatusCommandHandlers :
    IRequestHandler<SuspendStoreCommand, AdminStoreDetailsDto>,
    IRequestHandler<ReactivateStoreCommand, AdminStoreDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _user;
    private readonly IUserAccounts _accounts;
    private readonly TimeProvider _time;
    private readonly AuditTrail _audit;
    private readonly AdminStoreReader _reader;

    public StoreStatusCommandHandlers(
        IApplicationDbContext context, IUser user, IUserAccounts accounts, TimeProvider time, AuditTrail audit, AdminStoreReader reader)
    {
        _context = context;
        _user = user;
        _accounts = accounts;
        _time = time;
        _audit = audit;
        _reader = reader;
    }

    public async Task<AdminStoreDetailsDto> Handle(SuspendStoreCommand request, CancellationToken cancellationToken)
    {
        var (adminId, adminName) = await AdminAsync(cancellationToken);
        var store = await StoreAsync(request.StoreId, cancellationToken);

        store.Suspend(request.Reason, adminId, _time.GetUtcNow());
        _audit.Add(new AuditEntry(
            AuditActions.StoreSuspended, adminId, adminName, IpAddress: null, store.Id, nameof(Store),
            store.Id.ToString(CultureInfo.InvariantCulture), AuditTrail.Details(new { reason = store.SuspensionReason }),
            OldValues: AuditTrail.Details(new { status = StoreStatus.Active.ToString() })));
        await SaveAsync(cancellationToken);

        return await _reader.ReadAsync(store.Id, cancellationToken);
    }

    public async Task<AdminStoreDetailsDto> Handle(ReactivateStoreCommand request, CancellationToken cancellationToken)
    {
        var (adminId, adminName) = await AdminAsync(cancellationToken);
        var store = await StoreAsync(request.StoreId, cancellationToken);
        var previousReason = store.SuspensionReason;

        store.Reactivate();
        _audit.Add(new AuditEntry(
            AuditActions.StoreReactivated, adminId, adminName, IpAddress: null, store.Id, nameof(Store),
            store.Id.ToString(CultureInfo.InvariantCulture), AuditTrail.Details(new { status = StoreStatus.Active.ToString() }),
            OldValues: AuditTrail.Details(new { status = StoreStatus.Suspended.ToString(), reason = previousReason })));
        await SaveAsync(cancellationToken);

        return await _reader.ReadAsync(store.Id, cancellationToken);
    }

    private async Task<Store> StoreAsync(int storeId, CancellationToken cancellationToken) =>
        await _context.Stores.FirstOrDefaultAsync(s => s.Id == storeId, cancellationToken)
        ?? throw new ResourceNotFoundException("Cette boutique est introuvable.");

    private async Task<(string Id, string? Name)> AdminAsync(CancellationToken cancellationToken)
    {
        var id = _user.Id ?? throw new AuthenticationFailedException("Session invalide. Veuillez vous reconnecter.");
        var account = await _accounts.GetAccountAsync(id, cancellationToken);
        return (id, account?.Email ?? account?.Phone);
    }

    /// <summary>
    /// The status check in <see cref="Store.Suspend"/> / <see cref="Store.Reactivate"/> refuses a repeated click. Two
    /// administrators acting at the very same moment are both audited; the last reason is kept.
    /// </summary>
    private Task SaveAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);
}
