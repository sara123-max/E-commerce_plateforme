using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Catalogue.Stock;

/// <summary>
/// Something to restock: a product without variants, or ONE variant (a size can run out while the product
/// total looks fine). Level uses the product's alert threshold (US-017).
/// </summary>
public sealed record StockAlertDto(
    int ProductId,
    string ProductName,
    int? VariantId,
    string? VariantLabel,
    string Sku,
    int StockQuantity,
    int LowStockThreshold,
    StockLevel Level);

public sealed record StockSummaryDto(int LowCount, int OutOfStockCount);

/// <summary>Products and variants at or below their alert threshold, emptiest first, paginated.</summary>
public sealed record GetStockAlertsQuery(StockLevel? Level = null, int? Page = null, int? PageSize = null)
    : IRequest<PagedResult<StockAlertDto>>;

/// <summary>How many items are low / out of stock (badge of the dashboard and of the menu).</summary>
public sealed record GetStockSummaryQuery : IRequest<StockSummaryDto>;

public sealed class GetStockAlertsQueryHandler :
    IRequestHandler<GetStockAlertsQuery, PagedResult<StockAlertDto>>,
    IRequestHandler<GetStockSummaryQuery, StockSummaryDto>
{
    private readonly IApplicationDbContext _context;

    public GetStockAlertsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<StockAlertDto>> Handle(GetStockAlertsQuery request, CancellationToken cancellationToken)
    {
        var alerts = (await LoadAsync(cancellationToken))
            .Where(a => request.Level is null || a.Level == request.Level)
            .OrderBy(a => a.StockQuantity)
            .ThenBy(a => a.ProductName)
            .ThenBy(a => a.VariantLabel)
            .ToList();

        var (page, size) = Paging.Normalize(request.Page, request.PageSize);
        return new PagedResult<StockAlertDto>([.. alerts.Skip((page - 1) * size).Take(size)], page, size, alerts.Count);
    }

    public async Task<StockSummaryDto> Handle(GetStockSummaryQuery request, CancellationToken cancellationToken)
    {
        var alerts = await LoadAsync(cancellationToken);
        return new StockSummaryDto(
            alerts.Count(a => a.Level == StockLevel.Low),
            alerts.Count(a => a.Level == StockLevel.OutOfStock));
    }

    /// <summary>
    /// Two small SQL queries (tenant-filtered): products without variants at or under their threshold, and
    /// variants at or under their product's threshold. Only the alerting rows are read, so the list stays short.
    /// </summary>
    private async Task<List<StockAlertDto>> LoadAsync(CancellationToken cancellationToken)
    {
        var products = await _context.Products
            .AsNoTracking()
            .Where(p => !p.Variants.Any() && p.StockQuantity <= p.LowStockThreshold)
            .Select(p => new { p.Id, p.Name, p.Sku, p.StockQuantity, p.LowStockThreshold })
            .ToListAsync(cancellationToken);

        var variants = await _context.ProductVariants
            .AsNoTracking()
            .Where(v => v.StockQuantity <= v.Product.LowStockThreshold)
            .Select(v => new
            {
                v.ProductId,
                ProductName = v.Product.Name,
                v.Id,
                v.Size,
                v.Color,
                v.Material,
                v.Sku,
                v.StockQuantity,
                v.Product.LowStockThreshold,
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. products.Select(p => new StockAlertDto(
                p.Id, p.Name, null, null, p.Sku, p.StockQuantity, p.LowStockThreshold,
                Product.LevelFor(p.StockQuantity, p.LowStockThreshold))),
            .. variants.Select(v => new StockAlertDto(
                v.ProductId, v.ProductName, v.Id,
                string.Join(" / ", new[] { v.Size, v.Color, v.Material }.Where(o => o is not null)),
                v.Sku, v.StockQuantity, v.LowStockThreshold,
                Product.LevelFor(v.StockQuantity, v.LowStockThreshold))),
        ];
    }
}
