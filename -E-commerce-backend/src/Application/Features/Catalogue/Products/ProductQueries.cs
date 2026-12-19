using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Images;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Catalogue.Products;

/// <summary>
/// Paginated product list of the current shop. Search: name or SKU (product or variant), without case.
/// Category: the category AND its sub-categories. Stock: in stock / low (≤ alert threshold) / out.
/// </summary>
public sealed record GetProductsQuery(
    int? Page = null,
    int? PageSize = null,
    string? Search = null,
    int? CategoryId = null,
    ProductStatus? Status = null,
    StockFilter? Stock = null,
    ProductSort? Sort = null) : IRequest<PagedResult<ProductListItemDto>>;

public sealed class GetProductsQueryHandler : IRequestHandler<GetProductsQuery, PagedResult<ProductListItemDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;

    public GetProductsQueryHandler(IApplicationDbContext context, IFileStorage storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<PagedResult<ProductListItemDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        // Tenant filter: only the current shop's products.
        var query = _context.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term)
                || p.Sku.ToLower().Contains(term)
                || p.Variants.Any(v => v.Sku.ToLower().Contains(term)));
        }

        if (request.CategoryId is { } categoryId)
        {
            var ids = await ProductRules.WithDescendantsAsync(_context, categoryId, cancellationToken);
            query = query.Where(p => p.CategoryId != null && ids.Contains(p.CategoryId.Value));
        }

        if (request.Status is { } status)
        {
            query = query.Where(p => p.Status == status);
        }

        query = request.Stock switch
        {
            StockFilter.OutOfStock => query.Where(p => p.StockQuantity <= 0),
            StockFilter.Low => query.Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.LowStockThreshold),
            StockFilter.InStock => query.Where(p => p.StockQuantity > p.LowStockThreshold),
            _ => query,
        };

        query = request.Sort switch
        {
            ProductSort.Name => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
            ProductSort.PriceAsc => query.OrderBy(p => p.Price).ThenBy(p => p.Id),
            ProductSort.PriceDesc => query.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            ProductSort.StockAsc => query.OrderBy(p => p.StockQuantity).ThenBy(p => p.Id),
            _ => query.OrderByDescending(p => p.Created).ThenByDescending(p => p.Id),
        };

        var page = await query
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Sku,
                p.CategoryId,
                CategoryName = p.Category != null ? p.Category.Name : null,
                p.Price,
                p.PromoPrice,
                p.StockQuantity,
                p.LowStockThreshold,
                p.Status,
                VariantCount = p.Variants.Count,
                ThumbnailKey = p.Images.Where(i => i.IsPrimary).Select(i => i.ThumbnailKey).FirstOrDefault(),
            })
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return new PagedResult<ProductListItemDto>(
            [
                .. page.Items.Select(p => new ProductListItemDto(
                    p.Id, p.Name, p.Sku, p.CategoryId, p.CategoryName, p.Price, p.PromoPrice, p.StockQuantity,
                    p.LowStockThreshold, Product.LevelFor(p.StockQuantity, p.LowStockThreshold), p.Status, p.VariantCount,
                    p.ThumbnailKey is null ? null : _storage.GetPublicUrl(p.ThumbnailKey))),
            ],
            page.Page, page.PageSize, page.Total);
    }
}

public sealed record GetProductQuery(int Id) : IRequest<ProductDetailsDto>;

public sealed class GetProductQueryHandler : IRequestHandler<GetProductQuery, ProductDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentMembership _membership;
    private readonly IFileStorage _storage;

    public GetProductQueryHandler(IApplicationDbContext context, ICurrentMembership membership, IFileStorage storage)
    {
        _context = context;
        _membership = membership;
        _storage = storage;
    }

    public async Task<ProductDetailsDto> Handle(GetProductQuery request, CancellationToken cancellationToken)
    {
        var product = await _context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw ProductRules.NotFound();

        // US-016 / D20: the purchase cost is only sent to roles that edit products.
        var canSeeCost = _membership.HasPermission(Permissions.ProductsWrite);

        return ProductMapping.ToDetails(product, canSeeCost, _storage);
    }
}

internal static class ProductMapping
{
    public static ProductDetailsDto ToDetails(Product product, bool canSeeCost, IFileStorage storage) => new(
        product.Id,
        product.Name,
        product.Sku,
        product.ShortDescription,
        product.Description,
        product.Price,
        product.PromoPrice,
        canSeeCost ? product.CostPrice : null,
        product.StockQuantity,
        product.LowStockThreshold,
        product.CurrentStockLevel,
        product.Status,
        product.CategoryId,
        product.Category?.Name,
        [.. product.Variants.OrderBy(v => v.Id).Select(v => ToVariant(v, product))],
        ProductImageRules.ToDtos(product.Images, storage),
        product.Created,
        product.LastModified);

    public static VariantDto ToVariant(ProductVariant variant, Product product) => new(
        variant.Id,
        variant.Size,
        variant.Color,
        variant.Material,
        variant.Label,
        variant.Sku,
        variant.Price,
        variant.Price ?? product.PromoPrice ?? product.Price,
        variant.StockQuantity,
        Product.LevelFor(variant.StockQuantity, product.LowStockThreshold));
}
