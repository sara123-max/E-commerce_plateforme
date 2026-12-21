using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Dashboard;

// Storefront audience and customer loyalty (D51). Only real, stored data:
// - visits: one per visitor (a random id made by the browser) and shop day; "visitors right now" = seen in the last
//   5 minutes; product views: unique per product, visitor and day. Nothing identifies a person (no IP, no account);
// - loyal customers: from the shop's Delivered orders (same rule as the revenue, D36).

/// <summary>A storefront page view. <paramref name="VisitorId"/>: random id kept by the browser.</summary>
/// <param name="ProductId">The product of the page, when it is a product page.</param>
public sealed record RecordVisitCommand(Guid VisitorId, int? ProductId = null) : IRequest;

public sealed class RecordVisitCommandValidator : AbstractValidator<RecordVisitCommand>
{
    public RecordVisitCommandValidator()
    {
        RuleFor(c => c.VisitorId).NotEmpty().WithMessage("Identifiant de visiteur manquant.").OverridePropertyName("visitorId");
        RuleFor(c => c.ProductId).GreaterThan(0).When(c => c.ProductId is not null).OverridePropertyName("productId");
    }
}

public sealed class RecordVisitCommandHandler : IRequestHandler<RecordVisitCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IVisitRecorder _recorder;
    private readonly TimeProvider _time;

    public RecordVisitCommandHandler(IApplicationDbContext context, ITenantContext tenant, IVisitRecorder recorder, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _recorder = recorder;
        _time = time;
    }

    public async Task Handle(RecordVisitCommand request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;
        var now = _time.GetUtcNow();
        var zone = await OrderDates.ShopTimeZoneAsync(_context, storeId, cancellationToken);
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

        // Only a product on sale in THIS shop is counted (tenant filter); anything else counts as a plain page view.
        int? productId = null;
        if (request.ProductId is { } id
            && await _context.Products.AnyAsync(p => p.Id == id && p.Status == ProductStatus.Active, cancellationToken))
        {
            productId = id;
        }

        await _recorder.RecordAsync(storeId, request.VisitorId, day, now, productId, cancellationToken);
    }
}

/// <summary>
/// Today in the shop. Visits are compared with yesterday at the same time of day; orders and the ordered amount with
/// the WHOLE of yesterday (decided by the user 2026-12-21).
/// </summary>
/// <param name="VisitorsNow">Visitors seen in the last <see cref="StoreAnalyticsQueryHandlers.LiveMinutes"/> minutes.</param>
/// <param name="Visits">Visitors of today (one per visitor).</param>
/// <param name="Orders">Orders placed today, cancelled excluded.</param>
/// <param name="OrderedAmount">Total of those orders (ordered, not yet necessarily delivered: the revenue counts deliveries, D36).</param>
public sealed record DashboardTodayDto(
    DateOnly Day,
    DateTimeOffset MeasuredAt,
    int VisitorsNow,
    int LiveWindowMinutes,
    int Visits,
    int VisitsYesterday,
    int Orders,
    int OrdersYesterday,
    decimal OrderedAmount,
    decimal OrderedAmountYesterday);

public sealed record GetDashboardTodayQuery : IRequest<DashboardTodayDto>;

/// <summary>A product ranked by unique views (one per visitor and day) in the period.</summary>
public sealed record ViewedProductDto(int ProductId, string Name, string Sku, decimal Price, decimal? PromoPrice, ProductStatus Status, int Views);

/// <summary><see cref="TotalViews"/>: unique views of every product in the period, not only the listed ones.</summary>
public sealed record MostViewedProductsDto(DateOnly From, DateOnly To, int TotalViews, IReadOnlyList<ViewedProductDto> Products);

/// <param name="Limit">How many products (1–50, default 5).</param>
public sealed record GetMostViewedProductsQuery(DateOnly? From = null, DateOnly? To = null, int? Limit = null)
    : IRequest<MostViewedProductsDto>, IDashboardPeriod;

public sealed class GetMostViewedProductsQueryValidator : DashboardPeriodValidator<GetMostViewedProductsQuery>
{
    public GetMostViewedProductsQueryValidator()
    {
        RuleFor(q => q.Limit).InclusiveBetween(1, 50).When(q => q.Limit is not null)
            .WithMessage("Entre 1 et 50 produits.").OverridePropertyName("limit");
    }
}

/// <summary>
/// A loyal customer: <see cref="DeliveredOrders"/> and <see cref="TotalSpent"/> come from the customer's Delivered orders
/// (since the first order); <see cref="LastOrderAt"/> is the latest order placed (cancelled excluded).
/// <see cref="City"/>: city of the default address, if any.
/// </summary>
public sealed record LoyalCustomerDto(
    int CustomerId, string FullName, string? Email, string? Phone, string? City, int DeliveredOrders, decimal TotalSpent,
    DateTimeOffset LastOrderAt);

/// <param name="Limit">How many customers (1–50, default 5).</param>
public sealed record GetLoyalCustomersQuery(int? Limit = null) : IRequest<IReadOnlyList<LoyalCustomerDto>>;

public sealed class GetLoyalCustomersQueryValidator : AbstractValidator<GetLoyalCustomersQuery>
{
    public GetLoyalCustomersQueryValidator()
    {
        RuleFor(q => q.Limit).InclusiveBetween(1, 50).When(q => q.Limit is not null)
            .WithMessage("Entre 1 et 50 clients.").OverridePropertyName("limit");
    }
}

public sealed class StoreAnalyticsQueryHandlers :
    IRequestHandler<GetDashboardTodayQuery, DashboardTodayDto>,
    IRequestHandler<GetMostViewedProductsQuery, MostViewedProductsDto>,
    IRequestHandler<GetLoyalCustomersQuery, IReadOnlyList<LoyalCustomerDto>>
{
    /// <summary>"Right now" = seen during the last 5 minutes.</summary>
    public const int LiveMinutes = 5;

    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly DashboardReader _reader;
    private readonly TimeProvider _time;

    public StoreAnalyticsQueryHandlers(IApplicationDbContext context, ITenantContext tenant, DashboardReader reader, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _reader = reader;
        _time = time;
    }

    public async Task<DashboardTodayDto> Handle(GetDashboardTodayQuery request, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var zone = await OrderDates.ShopTimeZoneAsync(_context, _tenant.RequiredStoreId, cancellationToken);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var yesterday = today.AddDays(-1);
        var startToday = OrderDates.StartOfDay(today, zone);
        var startYesterday = OrderDates.StartOfDay(yesterday, zone);
        // Visits: yesterday up to the same time of day as now.
        var sameTimeYesterday = startYesterday + (now - startToday);

        var liveSince = now.AddMinutes(-LiveMinutes);
        var visitorsNow = await _context.StoreVisits
            .Where(v => v.LastSeenAt >= liveSince)
            .Select(v => v.VisitorId)
            .Distinct()
            .CountAsync(cancellationToken);
        var visits = await _context.StoreVisits.CountAsync(v => v.Day == today, cancellationToken);
        var visitsYesterday = await _context.StoreVisits.CountAsync(
            v => v.Day == yesterday && v.FirstSeenAt < sameTimeYesterday, cancellationToken);

        var placed = _context.Orders.Where(o => o.Status != OrderStatus.Cancelled);
        var todayOrders = placed.Where(o => o.PlacedAt >= startToday && o.PlacedAt <= now);
        // Orders and amount: the whole of yesterday.
        var yesterdayOrders = placed.Where(o => o.PlacedAt >= startYesterday && o.PlacedAt < startToday);

        return new DashboardTodayDto(
            today, now, visitorsNow, LiveMinutes, visits, visitsYesterday,
            await todayOrders.CountAsync(cancellationToken),
            await yesterdayOrders.CountAsync(cancellationToken),
            await todayOrders.SumAsync(o => o.Total, cancellationToken),
            await yesterdayOrders.SumAsync(o => o.Total, cancellationToken));
    }

    public async Task<MostViewedProductsDto> Handle(GetMostViewedProductsQuery request, CancellationToken cancellationToken)
    {
        var period = await _reader.PeriodAsync(request, defaultDays: 30, cancellationToken);
        var limit = request.Limit ?? 5;

        var views = _context.ProductViews.Where(v => v.Day >= period.From && v.Day <= period.To);
        var total = await views.CountAsync(cancellationToken);

        var ranked = await views
            .GroupBy(v => v.ProductId)
            .Select(g => new { ProductId = g.Key, Views = g.Count() })
            .OrderByDescending(x => x.Views).ThenBy(x => x.ProductId)
            .Take(limit)
            .ToListAsync(cancellationToken);

        var ids = ranked.Select(r => r.ProductId).ToList();
        var products = await _context.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.Sku, p.Price, p.PromoPrice, p.Status })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var items = ranked
            .Where(r => products.ContainsKey(r.ProductId))
            .Select(r =>
            {
                var p = products[r.ProductId];
                return new ViewedProductDto(p.Id, p.Name, p.Sku, p.Price, p.PromoPrice, p.Status, r.Views);
            })
            .ToList();

        return new MostViewedProductsDto(period.From, period.To, total, items);
    }

    public async Task<IReadOnlyList<LoyalCustomerDto>> Handle(GetLoyalCustomersQuery request, CancellationToken cancellationToken)
    {
        var limit = request.Limit ?? 5;

        var top = await _context.Orders
            .Where(o => o.Status == OrderStatus.Delivered)
            .GroupBy(o => o.CustomerId)
            .Select(g => new { CustomerId = g.Key, Orders = g.Count(), Spent = g.Sum(o => o.Total) })
            .OrderByDescending(x => x.Orders).ThenByDescending(x => x.Spent).ThenBy(x => x.CustomerId)
            .Take(limit)
            .ToListAsync(cancellationToken);

        var ids = top.Select(t => t.CustomerId).ToList();
        var customers = await _context.Customers.AsNoTracking()
            .Where(c => ids.Contains(c.Id))
            .Select(c => new
            {
                c.Id,
                c.FullName,
                c.Email,
                c.Phone,
                City = c.Addresses.Where(a => a.IsDefault).Select(a => a.City).FirstOrDefault(),
            })
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        var lastOrders = await _context.Orders
            .Where(o => ids.Contains(o.CustomerId) && o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.CustomerId)
            .Select(g => new { CustomerId = g.Key, Last = g.Max(o => o.PlacedAt) })
            .ToDictionaryAsync(x => x.CustomerId, x => x.Last, cancellationToken);

        return
        [
            .. top
                .Where(t => customers.ContainsKey(t.CustomerId))
                .Select(t =>
                {
                    var c = customers[t.CustomerId];
                    return new LoyalCustomerDto(
                        c.Id, c.FullName, c.Email, c.Phone, c.City, t.Orders, t.Spent, lastOrders[t.CustomerId]);
                }),
        ];
    }
}
