using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Monitoring;

// Platform monitoring and system logs (US-062, US-063, D47, D48). Super Admin only (platform.monitoring.read).

/// <summary>What one shop uses: counted rows, measured file storage (null = not measurable), requests since the API start.</summary>
public sealed record ShopUsageDto(
    int StoreId, string Name, string Subdomain, StoreStatus Status, int Products, int Orders, int Customers, int Members,
    long? StorageBytes, long Requests);

public sealed record RequestSummaryDto(DateTimeOffset Since, long Total, long WithoutShop);

/// <summary>
/// Platform measures. <see cref="NotMeasured"/> lists, in plain words, what this installation cannot measure, so nobody
/// mistakes a missing value for a zero.
/// </summary>
public sealed record MonitoringDto(
    DateTimeOffset MeasuredAt,
    ProcessMetrics Process,
    long? DatabaseSizeBytes,
    RequestSummaryDto Requests,
    PagedResult<ShopUsageDto> Shops,
    IReadOnlyList<string> NotMeasured);

/// <summary><paramref name="Search"/>: shop name or subdomain. Shops sorted by requests (most active first).</summary>
public sealed record GetMonitoringQuery(int? Page = null, int? PageSize = null, string? Search = null) : IRequest<MonitoringDto>;

public enum SystemLogLevel
{
    Warning = 3,
    Error = 4,
    Critical = 5,
}

public sealed record SystemLogDto(
    int Id, DateTimeOffset Timestamp, string Level, string Category, string Message, string? Exception, int? StoreId,
    string? StoreName, string? RequestPath);

/// <param name="Level">This level and above (default Warning: everything kept).</param>
/// <param name="Search">Text in the message or the category.</param>
public sealed record GetSystemLogsQuery(
    int? Page = null,
    int? PageSize = null,
    int? StoreId = null,
    SystemLogLevel? Level = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    string? Search = null) : IRequest<PagedResult<SystemLogDto>>;

public sealed class GetMonitoringQueryValidator : AbstractValidator<GetMonitoringQuery>
{
    public GetMonitoringQueryValidator() =>
        RuleFor(q => q.Search).MaximumLength(100).OverridePropertyName("search");
}

public sealed class GetSystemLogsQueryValidator : AbstractValidator<GetSystemLogsQuery>
{
    public GetSystemLogsQueryValidator()
    {
        RuleFor(q => q.Level).IsInEnum().OverridePropertyName("level");
        RuleFor(q => q.Search).MaximumLength(200).OverridePropertyName("search");
        RuleFor(q => q.To).GreaterThanOrEqualTo(q => q.From).When(q => q.From is not null && q.To is not null)
            .WithMessage("La date de fin doit être après la date de début.").OverridePropertyName("to");
    }
}

public sealed class MonitoringQueryHandlers :
    IRequestHandler<GetMonitoringQuery, MonitoringDto>,
    IRequestHandler<GetSystemLogsQuery, PagedResult<SystemLogDto>>
{
    /// <summary>What cannot be measured here (D47): said explicitly, never replaced by invented numbers.</summary>
    public static readonly IReadOnlyList<string> NotMeasured =
    [
        "CPU et mémoire par boutique : toutes les boutiques partagent le même processus API.",
        "CPU, mémoire et disque du serveur : aucun outil de supervision d'infrastructure n'est connecté (seul le processus API est mesuré).",
        "Taille de la base de données par boutique : PostgreSQL ne la mesure pas par boutique (la taille totale est donnée).",
        "Historique des requêtes : les compteurs sont en mémoire et repartent de zéro au redémarrage de l'API.",
    ];

    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IApplicationDbContext _context;
    private readonly IPlatformMetrics _metrics;
    private readonly IRequestCounter _requests;
    private readonly TimeProvider _time;

    public MonitoringQueryHandlers(IApplicationDbContext context, IPlatformMetrics metrics, IRequestCounter requests, TimeProvider time)
    {
        _context = context;
        _metrics = metrics;
        _requests = requests;
        _time = time;
    }

    public async Task<MonitoringDto> Handle(GetMonitoringQuery request, CancellationToken cancellationToken)
    {
        var process = await _metrics.SampleProcessAsync(cancellationToken);
        var databaseSize = await _metrics.DatabaseSizeBytesAsync(cancellationToken);
        var counts = _requests.Snapshot();

        var stores = _context.Stores.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            stores = stores.Where(s => s.Name.ToLower().Contains(term) || s.Subdomain.Contains(term));
        }

        // Request counts live in memory: the (small) list of shops is sorted here, then one page is counted in SQL.
        var all = await stores.Select(s => new { s.Id, s.Name, s.Subdomain, s.Status }).ToListAsync(cancellationToken);
        var (page, size) = Paging.Normalize(request.Page, request.PageSize);
        var pageRows = all
            .OrderByDescending(s => counts.ByShop.GetValueOrDefault(s.Id))
            .ThenBy(s => s.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToList();
        var ids = pageRows.Select(s => s.Id).ToList();

        // Super Admin path: rows of several shops are counted, so ONLY the tenant filter is ignored, explicitly.
        var products = await CountByShopAsync(_context.Products.IgnoreQueryFilters(TenantFilter).Where(p => ids.Contains(p.StoreId)).Select(p => p.StoreId), cancellationToken);
        var orders = await CountByShopAsync(_context.Orders.IgnoreQueryFilters(TenantFilter).Where(o => ids.Contains(o.StoreId)).Select(o => o.StoreId), cancellationToken);
        var customers = await CountByShopAsync(_context.Customers.IgnoreQueryFilters(TenantFilter).Where(c => ids.Contains(c.StoreId)).Select(c => c.StoreId), cancellationToken);
        var members = await CountByShopAsync(
            _context.StoreMembers.IgnoreQueryFilters(TenantFilter)
                .Where(m => ids.Contains(m.StoreId) && (m.Status == MemberStatus.Active || m.Status == MemberStatus.Invited))
                .Select(m => m.StoreId),
            cancellationToken);

        var shops = pageRows.Select(s => new ShopUsageDto(
                s.Id, s.Name, s.Subdomain, s.Status,
                products.GetValueOrDefault(s.Id), orders.GetValueOrDefault(s.Id), customers.GetValueOrDefault(s.Id),
                members.GetValueOrDefault(s.Id), _metrics.ShopStorageBytes(s.Id), counts.ByShop.GetValueOrDefault(s.Id)))
            .ToList();

        return new MonitoringDto(
            _time.GetUtcNow(),
            process,
            databaseSize,
            new RequestSummaryDto(counts.Since, counts.Total, counts.WithoutShop),
            new PagedResult<ShopUsageDto>(shops, page, size, all.Count),
            NotMeasured);
    }

    public async Task<PagedResult<SystemLogDto>> Handle(GetSystemLogsQuery request, CancellationToken cancellationToken)
    {
        var logs = _context.SystemLogs.AsNoTracking();

        if (request.StoreId is { } storeId)
        {
            logs = logs.Where(l => l.StoreId == storeId);
        }

        var minimum = (int)(request.Level ?? SystemLogLevel.Warning);
        logs = logs.Where(l => l.Severity >= minimum);

        if (request.From is { } from)
        {
            logs = logs.Where(l => l.Timestamp >= from);
        }

        if (request.To is { } to)
        {
            logs = logs.Where(l => l.Timestamp <= to);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            logs = logs.Where(l => l.Message.ToLower().Contains(term) || l.Category.ToLower().Contains(term));
        }

        return await logs
            .OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id)
            .Select(l => new SystemLogDto(
                l.Id, l.Timestamp, l.Level, l.Category, l.Message, l.Exception, l.StoreId,
                _context.Stores.Where(s => s.Id == l.StoreId).Select(s => s.Name).FirstOrDefault(),
                l.RequestPath))
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);
    }

    private static async Task<Dictionary<int, int>> CountByShopAsync(IQueryable<int> storeIds, CancellationToken cancellationToken) =>
        await storeIds
            .GroupBy(id => id)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
}
