using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Dashboard;

// Merchant dashboard figures (US-052…054, D36). Everything comes from the CURRENT shop's stored orders (tenant filter):
// - revenue (chiffre d'affaires) = totals of Delivered orders, dated by their delivery day; Returned orders are excluded;
// - orders (commandes) = orders placed in the period, except Cancelled;
// - products sold = units of the lines of Delivered orders (same dating as the revenue);
// - customers = customer accounts of the shop (+ the new ones in the period);
// - visits = storefront visitors, one per visitor and shop day (D51);
// - previous = the same figures for the period of the same length just before, and the change in percent.
// Days are the shop's days (its time zone). Prices and names come from the orders' copies, never from the catalogue.

/// <summary>
/// The KPIs of a period (from / to: shop days, both included), with the previous period of the same length and the
/// change in percent.
/// </summary>
public sealed record DashboardKpisDto(
    DateOnly From,
    DateOnly To,
    decimal Revenue,
    int Orders,
    int ProductsSold,
    int Customers,
    int NewCustomers,
    int Visits,
    PeriodFiguresDto Previous,
    DashboardChangesDto Changes);

/// <summary>The figures of one period (used for the previous period).</summary>
public sealed record PeriodFiguresDto(DateOnly From, DateOnly To, decimal Revenue, int Orders, int ProductsSold, int NewCustomers, int Visits);

/// <summary>Change against the previous period, in percent (one decimal). Null when the previous value is 0 (no base).</summary>
public sealed record DashboardChangesDto(decimal? Revenue, decimal? Orders, decimal? ProductsSold, decimal? NewCustomers, decimal? Visits)
{
    public static DashboardChangesDto Between(PeriodFiguresDto current, PeriodFiguresDto previous) => new(
        Percent(current.Revenue, previous.Revenue),
        Percent(current.Orders, previous.Orders),
        Percent(current.ProductsSold, previous.ProductsSold),
        Percent(current.NewCustomers, previous.NewCustomers),
        Percent(current.Visits, previous.Visits));

    private static decimal? Percent(decimal current, decimal previous) =>
        previous == 0 ? null : Math.Round((current - previous) / previous * 100m, 1, MidpointRounding.AwayFromZero);
}

public enum SalesGranularity
{
    Day = 1,
    Month = 2,

    /// <summary>Weeks from Monday to Sunday.</summary>
    Week = 3,
}

/// <summary>
/// One point of the sales chart: the day, the Monday of the week or the first day of the month, and its figures.
/// Empty periods are 0. The first and last weeks may be cut by the period: only its days are counted.
/// </summary>
public sealed record SalesPointDto(DateOnly Period, decimal Revenue, int DeliveredOrders, int ProductsSold, int Orders);

public sealed record SalesChartDto(DateOnly From, DateOnly To, SalesGranularity Granularity, IReadOnlyList<SalesPointDto> Points);

/// <summary>
/// A product ranked by units sold in Delivered orders. <see cref="ProductId"/> is null when the product was deleted since
/// (its sales are kept, from the order lines' copies).
/// </summary>
public sealed record TopProductDto(int? ProductId, string Name, string Sku, int QuantitySold, decimal Revenue, bool StillInCatalogue);

/// <param name="From">First shop day (default: 29 days before <paramref name="To"/>).</param>
/// <param name="To">Last shop day, included (default: today).</param>
public sealed record GetDashboardKpisQuery(DateOnly? From = null, DateOnly? To = null) : IRequest<DashboardKpisDto>, IDashboardPeriod;

/// <param name="Granularity">Day (default; at most 366 days), Week (Monday to Sunday) or Month (at most 60 months).</param>
public sealed record GetSalesChartQuery(DateOnly? From = null, DateOnly? To = null, SalesGranularity? Granularity = null)
    : IRequest<SalesChartDto>, IDashboardPeriod;

/// <param name="Limit">How many products (1–50, default 10).</param>
public sealed record GetTopProductsQuery(DateOnly? From = null, DateOnly? To = null, int? Limit = null)
    : IRequest<IReadOnlyList<TopProductDto>>, IDashboardPeriod;

public interface IDashboardPeriod
{
    DateOnly? From { get; }
    DateOnly? To { get; }
}

public abstract class DashboardPeriodValidator<T> : AbstractValidator<T>
    where T : IDashboardPeriod
{
    /// <summary>Longest period accepted (5 years): enough for any chart, refuses accidental huge scans.</summary>
    public const int MaxDays = 1830;

    protected DashboardPeriodValidator()
    {
        RuleFor(q => q.To)
            .Must((q, to) => q.From is null || to is null || to.Value >= q.From.Value)
            .WithMessage("La date de fin doit être après la date de début.")
            .OverridePropertyName("to");
        RuleFor(q => q.From)
            .Must((q, from) => from is null || q.To is null || q.To.Value.DayNumber - from.Value.DayNumber < MaxDays)
            .WithMessage("La période est limitée à 5 ans.")
            .OverridePropertyName("from");
    }
}

public sealed class GetDashboardKpisQueryValidator : DashboardPeriodValidator<GetDashboardKpisQuery>;

public sealed class GetSalesChartQueryValidator : DashboardPeriodValidator<GetSalesChartQuery>
{
    public GetSalesChartQueryValidator()
    {
        RuleFor(q => q.Granularity).IsInEnum().OverridePropertyName("granularity");
        RuleFor(q => q)
            .Must(q => q.From is null || q.To is null || q.Granularity is SalesGranularity.Month or SalesGranularity.Week
                       || q.To.Value.DayNumber - q.From.Value.DayNumber < 366)
            .WithMessage("Un graphique par jour couvre au plus 366 jours : choisissez le graphique par mois.")
            .OverridePropertyName("from");
    }
}

public sealed class GetTopProductsQueryValidator : DashboardPeriodValidator<GetTopProductsQuery>
{
    public GetTopProductsQueryValidator()
    {
        RuleFor(q => q.Limit).InclusiveBetween(1, 50).When(q => q.Limit is not null)
            .WithMessage("Entre 1 et 50 produits.").OverridePropertyName("limit");
    }
}

/// <summary>The period's bounds as shop days and as UTC moments [start, end).</summary>
internal sealed record DashboardPeriod(DateOnly From, DateOnly To, DateTimeOffset Start, DateTimeOffset End, TimeZoneInfo Zone)
{
    public DateOnly LocalDay(DateTimeOffset moment) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Zone).DateTime);
}

/// <summary>Reads the CURRENT shop's orders for the dashboard (tenant-filtered).</summary>
public sealed class DashboardReader
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public DashboardReader(IApplicationDbContext context, ITenantContext tenant, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _time = time;
    }

    internal async Task<DashboardPeriod> PeriodAsync(IDashboardPeriod request, int defaultDays, CancellationToken cancellationToken)
    {
        var zone = await OrderDates.ShopTimeZoneAsync(_context, _tenant.RequiredStoreId, cancellationToken);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone).DateTime);
        var to = request.To ?? (request.From is { } f && f > today ? f : today);
        var from = request.From ?? to.AddDays(-(defaultDays - 1));
        return Between(from, to, zone);
    }

    internal static DashboardPeriod Between(DateOnly from, DateOnly to, TimeZoneInfo zone) =>
        new(from, to, OrderDates.StartOfDay(from, zone), OrderDates.StartOfDay(to.AddDays(1), zone), zone);

    /// <summary>The figures of one period (revenue, orders, products sold, new customers, visits).</summary>
    internal async Task<PeriodFiguresDto> FiguresAsync(DashboardPeriod period, CancellationToken cancellationToken)
    {
        var deliveries = await DeliveriesAsync(period, cancellationToken);
        var orders = await _context.Orders.CountAsync(
            o => o.Status != OrderStatus.Cancelled && o.PlacedAt >= period.Start && o.PlacedAt < period.End, cancellationToken);
        var newCustomers = await _context.Customers.CountAsync(
            c => c.Created >= period.Start && c.Created < period.End, cancellationToken);
        var visits = await _context.StoreVisits.CountAsync(
            v => v.Day >= period.From && v.Day <= period.To, cancellationToken);

        return new PeriodFiguresDto(
            period.From, period.To, deliveries.Sum(d => d.Total), orders, deliveries.Sum(d => d.Units), newCustomers, visits);
    }

    /// <summary>Delivered orders whose delivery happened in the period (still Delivered: a later return removes them).</summary>
    internal async Task<IReadOnlyList<(DateOnly Day, decimal Total, int Units)>> DeliveriesAsync(
        DashboardPeriod period, CancellationToken cancellationToken)
    {
        // Each order reaches Delivered at most once (D29): one history row, so nothing is counted twice.
        var rows = await (
                from h in _context.OrderStatusHistory
                where h.ToStatus == OrderStatus.Delivered && h.ChangedAt >= period.Start && h.ChangedAt < period.End
                join o in _context.Orders on h.OrderId equals o.Id
                where o.Status == OrderStatus.Delivered
                select new { h.ChangedAt, o.Total, Units = o.Items.Sum(i => i.Quantity) })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return [.. rows.Select(r => (period.LocalDay(r.ChangedAt), r.Total, r.Units))];
    }

    /// <summary>Days on which the period's non-cancelled orders were placed.</summary>
    internal async Task<IReadOnlyList<DateOnly>> PlacedDaysAsync(DashboardPeriod period, CancellationToken cancellationToken)
    {
        var placed = await _context.Orders.AsNoTracking()
            .Where(o => o.Status != OrderStatus.Cancelled && o.PlacedAt >= period.Start && o.PlacedAt < period.End)
            .Select(o => o.PlacedAt)
            .ToListAsync(cancellationToken);

        return [.. placed.Select(period.LocalDay)];
    }
}

public sealed class DashboardQueryHandlers :
    IRequestHandler<GetDashboardKpisQuery, DashboardKpisDto>,
    IRequestHandler<GetSalesChartQuery, SalesChartDto>,
    IRequestHandler<GetTopProductsQuery, IReadOnlyList<TopProductDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly DashboardReader _reader;

    public DashboardQueryHandlers(IApplicationDbContext context, DashboardReader reader)
    {
        _context = context;
        _reader = reader;
    }

    public async Task<DashboardKpisDto> Handle(GetDashboardKpisQuery request, CancellationToken cancellationToken)
    {
        var period = await _reader.PeriodAsync(request, defaultDays: 30, cancellationToken);
        var current = await _reader.FiguresAsync(period, cancellationToken);

        // The previous period has the same number of days and ends the day before.
        var days = period.To.DayNumber - period.From.DayNumber + 1;
        var previousTo = period.From.AddDays(-1);
        var previous = await _reader.FiguresAsync(
            DashboardReader.Between(previousTo.AddDays(-(days - 1)), previousTo, period.Zone), cancellationToken);

        var customers = await _context.Customers.CountAsync(cancellationToken);

        return new DashboardKpisDto(
            period.From, period.To, current.Revenue, current.Orders, current.ProductsSold, customers, current.NewCustomers,
            current.Visits, previous, DashboardChangesDto.Between(current, previous));
    }

    public async Task<SalesChartDto> Handle(GetSalesChartQuery request, CancellationToken cancellationToken)
    {
        var granularity = request.Granularity ?? SalesGranularity.Day;
        var period = await _reader.PeriodAsync(request, defaultDays: granularity == SalesGranularity.Month ? 365 : 30, cancellationToken);
        if (granularity == SalesGranularity.Month && request.From is null)
        {
            // Default monthly chart: the last 12 whole months, this one included.
            var first = new DateOnly(period.To.Year, period.To.Month, 1).AddMonths(-11);
            period = period with { From = first, Start = OrderDates.StartOfDay(first, period.Zone) };
        }

        DateOnly Bucket(DateOnly day) => granularity switch
        {
            SalesGranularity.Month => new DateOnly(day.Year, day.Month, 1),
            // The Monday of the day's week (DayOfWeek: Sunday = 0, Monday = 1...).
            SalesGranularity.Week => day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),
            _ => day,
        };

        DateOnly Next(DateOnly bucket) => granularity switch
        {
            SalesGranularity.Month => bucket.AddMonths(1),
            SalesGranularity.Week => bucket.AddDays(7),
            _ => bucket.AddDays(1),
        };

        var deliveries = (await _reader.DeliveriesAsync(period, cancellationToken))
            .GroupBy(d => Bucket(d.Day))
            .ToDictionary(g => g.Key, g => (Revenue: g.Sum(d => d.Total), Count: g.Count(), Units: g.Sum(d => d.Units)));
        var placed = (await _reader.PlacedDaysAsync(period, cancellationToken))
            .GroupBy(Bucket)
            .ToDictionary(g => g.Key, g => g.Count());

        // Every day, week or month of the period, including the empty ones (0), for the chart's axis.
        var points = new List<SalesPointDto>();
        for (var bucket = Bucket(period.From); bucket <= period.To; bucket = Next(bucket))
        {
            var sold = deliveries.GetValueOrDefault(bucket);
            points.Add(new SalesPointDto(bucket, sold.Revenue, sold.Count, sold.Units, placed.GetValueOrDefault(bucket)));
        }

        return new SalesChartDto(period.From, period.To, granularity, points);
    }

    public async Task<IReadOnlyList<TopProductDto>> Handle(GetTopProductsQuery request, CancellationToken cancellationToken)
    {
        var period = await _reader.PeriodAsync(request, defaultDays: 30, cancellationToken);
        var limit = request.Limit ?? 10;

        // Lines of the orders delivered in the period (still Delivered), from their own copies (name, SKU, price).
        var deliveredOrderIds =
            from h in _context.OrderStatusHistory
            where h.ToStatus == OrderStatus.Delivered && h.ChangedAt >= period.Start && h.ChangedAt < period.End
            join o in _context.Orders on h.OrderId equals o.Id
            where o.Status == OrderStatus.Delivered
            select o.Id;

        var lines = await _context.OrderItems.AsNoTracking()
            .Where(i => deliveredOrderIds.Contains(i.OrderId))
            .Select(i => new { i.ProductId, i.ProductName, i.Sku, i.Quantity, i.LineTotal, i.OrderId })
            .ToListAsync(cancellationToken);

        // One row per product (its variants together); a deleted product (ProductId null) is kept by its SKU copy.
        var ranked = lines
            .GroupBy(l => l.ProductId is { } id ? $"p:{id}" : $"sku:{l.Sku}")
            .Select(g =>
            {
                var latest = g.OrderByDescending(l => l.OrderId).First();
                return new TopProductDto(
                    latest.ProductId, latest.ProductName, latest.Sku, g.Sum(l => l.Quantity), g.Sum(l => l.LineTotal), latest.ProductId is not null);
            })
            .OrderByDescending(p => p.QuantitySold)
            .ThenByDescending(p => p.Revenue)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .Take(limit)
            .ToList();

        // A product still linked but no longer in the catalogue (should not happen: deletion sets the link to null).
        var ids = ranked.Where(p => p.ProductId is not null).Select(p => p.ProductId!.Value).ToList();
        var existing = await _context.Products.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync(cancellationToken);

        return [.. ranked.Select(p => p with { StillInCatalogue = p.ProductId is { } id && existing.Contains(id) })];
    }
}
