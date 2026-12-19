using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Admin;

/// <summary>Where a shop's subscription stands now (computed from the dates, D39).</summary>
public enum AdminSubscriptionState
{
    /// <summary>Free trial running.</summary>
    Trial = 1,

    /// <summary>Paid period running.</summary>
    Active = 2,

    /// <summary>Nothing running: the dashboard is read-only and the storefront closed.</summary>
    Expired = 3,
}

public enum AdminStoreSort
{
    /// <summary>Newest shops first (default).</summary>
    Created = 1,
    Name = 2,
    Subdomain = 3,
    Plan = 4,
    Status = 5,
    SubscriptionState = 6,
}

/// <summary>One shop in the Super Admin list (US-059). No customer data, no owner password or contact here.</summary>
public sealed record AdminStoreDto(
    int Id,
    string Name,
    string Subdomain,
    StoreStatus Status,
    DateTimeOffset Created,
    AdminSubscriptionState SubscriptionState,
    int? PlanId,
    string? PlanName,
    DateTimeOffset? SubscriptionEndsAt,
    bool HasPendingRequest);

/// <summary>
/// Every shop of the platform (Super Admin, US-059): search on name / subdomain, filters, sort, pages.
/// <paramref name="Descending"/> reverses the chosen sort (Created is newest first by default).
/// </summary>
public sealed record GetAllStoresQuery(
    int? Page = null,
    int? PageSize = null,
    string? Search = null,
    StoreStatus? Status = null,
    AdminSubscriptionState? SubscriptionState = null,
    int? PlanId = null,
    bool? HasPendingRequest = null,
    DateTimeOffset? CreatedFrom = null,
    DateTimeOffset? CreatedTo = null,
    AdminStoreSort? Sort = null,
    bool? Descending = null) : IRequest<PagedResult<AdminStoreDto>>;

public sealed class GetAllStoresQueryValidator : AbstractValidator<GetAllStoresQuery>
{
    public GetAllStoresQueryValidator()
    {
        RuleFor(q => q.Search).MaximumLength(100).WithMessage("La recherche est trop longue (100 caractères maximum).")
            .OverridePropertyName("search");
        RuleFor(q => q.Status).IsInEnum().OverridePropertyName("status");
        RuleFor(q => q.SubscriptionState).IsInEnum().OverridePropertyName("subscriptionState");
        RuleFor(q => q.Sort).IsInEnum().OverridePropertyName("sort");
        RuleFor(q => q.CreatedTo).GreaterThanOrEqualTo(q => q.CreatedFrom)
            .When(q => q.CreatedFrom is not null && q.CreatedTo is not null)
            .WithMessage("La date de fin doit être après la date de début.").OverridePropertyName("createdTo");
    }
}

public sealed class GetAllStoresQueryHandler : IRequestHandler<GetAllStoresQuery, PagedResult<AdminStoreDto>>
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _time;

    public GetAllStoresQueryHandler(IApplicationDbContext context, TimeProvider time)
    {
        _context = context;
        _time = time;
    }

    public async Task<PagedResult<AdminStoreDto>> Handle(GetAllStoresQuery request, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();

        // Super Admin code path (platform permission checked by the endpoint): the subscriptions of EVERY shop are read,
        // so ONLY the tenant filter is ignored, explicitly, for these read-only subqueries (CLAUDE.md §5).
        var subscriptions = _context.Subscriptions.IgnoreQueryFilters(TenantFilter).AsNoTracking();

        // The running-period rule of Subscription.UsableAt, written inline so EF Core can use it inside subqueries.
        var rows = _context.Stores.AsNoTracking().Select(st => new StoreRow
        {
            Id = st.Id,
            Name = st.Name,
            Subdomain = st.Subdomain,
            Status = st.Status,
            Created = st.Created,
            TrialRunning = subscriptions.Any(s => s.StoreId == st.Id
                && s.Status == SubscriptionStatus.Trial && s.TrialEndsAt > now),
            PaidRunning = subscriptions.Any(s => s.StoreId == st.Id
                && s.Status == SubscriptionStatus.Active && s.StartsAt <= now && s.EndsAt > now),
            PlanId = subscriptions
                .Where(s => s.StoreId == st.Id && s.Status == SubscriptionStatus.Active && s.StartsAt <= now && s.EndsAt > now)
                .OrderByDescending(s => s.Id).Select(s => s.PlanId).FirstOrDefault(),
            PlanName = subscriptions
                .Where(s => s.StoreId == st.Id && s.Status == SubscriptionStatus.Active && s.StartsAt <= now && s.EndsAt > now)
                .OrderByDescending(s => s.Id).Select(s => s.PlanName).FirstOrDefault(),
            PaidEndsAt = subscriptions
                .Where(s => s.StoreId == st.Id && s.Status == SubscriptionStatus.Active && s.StartsAt <= now && s.EndsAt > now)
                .OrderByDescending(s => s.Id).Select(s => s.EndsAt).FirstOrDefault(),
            TrialEndsAt = subscriptions
                .Where(s => s.StoreId == st.Id && s.Status == SubscriptionStatus.Trial && s.TrialEndsAt > now)
                .Select(s => s.TrialEndsAt).FirstOrDefault(),
            HasPendingRequest = subscriptions.Any(s => s.StoreId == st.Id && s.Status == SubscriptionStatus.Pending),
        });

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            rows = rows.Where(r => r.Name.ToLower().Contains(term) || r.Subdomain.Contains(term));
        }

        if (request.Status is { } status)
        {
            rows = rows.Where(r => r.Status == status);
        }

        rows = request.SubscriptionState switch
        {
            AdminSubscriptionState.Active => rows.Where(r => r.PaidRunning),
            AdminSubscriptionState.Trial => rows.Where(r => !r.PaidRunning && r.TrialRunning),
            AdminSubscriptionState.Expired => rows.Where(r => !r.PaidRunning && !r.TrialRunning),
            _ => rows,
        };

        if (request.PlanId is { } planId)
        {
            rows = rows.Where(r => r.PlanId == planId);
        }

        if (request.HasPendingRequest is { } pending)
        {
            rows = rows.Where(r => r.HasPendingRequest == pending);
        }

        if (request.CreatedFrom is { } from)
        {
            rows = rows.Where(r => r.Created >= from);
        }

        if (request.CreatedTo is { } to)
        {
            rows = rows.Where(r => r.Created <= to);
        }

        var descending = request.Descending ?? (request.Sort is null or AdminStoreSort.Created);
        rows = (request.Sort ?? AdminStoreSort.Created) switch
        {
            AdminStoreSort.Name => Order(rows, r => r.Name, descending),
            AdminStoreSort.Subdomain => Order(rows, r => r.Subdomain, descending),
            AdminStoreSort.Plan => Order(rows, r => r.PlanName, descending),
            AdminStoreSort.Status => Order(rows, r => r.Status, descending),
            AdminStoreSort.SubscriptionState => Order(rows, r => r.PaidRunning ? 2 : r.TrialRunning ? 1 : 3, descending),
            _ => Order(rows, r => r.Created, descending),
        };

        var page = await rows.ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return new PagedResult<AdminStoreDto>(
            [
                .. page.Items.Select(r => new AdminStoreDto(
                    r.Id, r.Name, r.Subdomain, r.Status, r.Created,
                    r.PaidRunning ? AdminSubscriptionState.Active
                        : r.TrialRunning ? AdminSubscriptionState.Trial
                        : AdminSubscriptionState.Expired,
                    r.PaidRunning ? r.PlanId : null,
                    r.PaidRunning ? r.PlanName : null,
                    r.PaidRunning ? r.PaidEndsAt : r.TrialEndsAt,
                    r.HasPendingRequest)),
            ],
            page.Page, page.PageSize, page.Total);
    }

    private static IQueryable<StoreRow> Order<TKey>(
        IQueryable<StoreRow> rows, System.Linq.Expressions.Expression<Func<StoreRow, TKey>> key, bool descending) =>
        descending
            ? rows.OrderByDescending(key).ThenByDescending(r => r.Id)
            : rows.OrderBy(key).ThenBy(r => r.Id);

    private sealed class StoreRow
    {
        public int Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Subdomain { get; init; } = string.Empty;
        public StoreStatus Status { get; init; }
        public DateTimeOffset Created { get; init; }
        public bool TrialRunning { get; init; }
        public bool PaidRunning { get; init; }
        public int? PlanId { get; init; }
        public string? PlanName { get; init; }
        public DateTimeOffset? PaidEndsAt { get; init; }
        public DateTimeOffset? TrialEndsAt { get; init; }
        public bool HasPendingRequest { get; init; }
    }
}
