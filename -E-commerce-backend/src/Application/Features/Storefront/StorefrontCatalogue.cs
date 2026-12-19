using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Storefront;

// Every query here runs for the shop resolved from the request host (storefront subdomain), through the
// tenant filter: a product of another shop simply does not exist. Only ACTIVE products are visible.

// ─── Shop identity ───────────────────────────────────────────────────────────────────────────────────

public sealed record GetStorefrontQuery : IRequest<StorefrontInfoDto>;

public sealed class GetStorefrontQueryHandler : IRequestHandler<GetStorefrontQuery, StorefrontInfoDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;

    public GetStorefrontQueryHandler(IApplicationDbContext context, ITenantContext tenant)
    {
        _context = context;
        _tenant = tenant;
    }

    public async Task<StorefrontInfoDto> Handle(GetStorefrontQuery request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;

        // Stores is a platform table: the shop is selected explicitly by the server-side tenant id.
        return await _context.Stores
            .AsNoTracking()
            .Where(s => s.Id == storeId)
            .Select(s => new StorefrontInfoDto(s.Name, s.Subdomain, s.Description, s.LogoUrl, s.Phone, s.Email, s.Address, s.Currency))
            .FirstAsync(cancellationToken);
    }
}

// ─── Categories ──────────────────────────────────────────────────────────────────────────────────────

public sealed record GetPublicCategoriesQuery : IRequest<IReadOnlyList<PublicCategoryDto>>;

public sealed class GetPublicCategoriesQueryHandler : IRequestHandler<GetPublicCategoriesQuery, IReadOnlyList<PublicCategoryDto>>
{
    private readonly IApplicationDbContext _context;

    public GetPublicCategoriesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PublicCategoryDto>> Handle(GetPublicCategoriesQuery request, CancellationToken cancellationToken) =>
        await _context.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new PublicCategoryDto(c.Id, c.Name, c.ParentId, c.Products.Count(p => p.Status == ProductStatus.Active)))
            .ToListAsync(cancellationToken);
}

// ─── Catalogue ───────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Catalogue (US-041): search by name, category (with its sub-categories), price range (the price the customer
/// pays: promotional price when there is one), products on promotion, in stock; sort; pages.
/// </summary>
public sealed record GetPublicProductsQuery(
    int? Page = null,
    int? PageSize = null,
    string? Search = null,
    int? CategoryId = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    bool? OnSale = null,
    bool? InStock = null,
    PublicProductSort? Sort = null) : IRequest<PagedResult<PublicProductListItemDto>>;

public sealed class GetPublicProductsQueryValidator : AbstractValidator<GetPublicProductsQuery>
{
    public GetPublicProductsQueryValidator()
    {
        RuleFor(q => q.Search)
            .MaximumLength(100).WithMessage("La recherche est trop longue (100 caractères maximum).")
            .OverridePropertyName("search");
        RuleFor(q => q.MinPrice)
            .GreaterThanOrEqualTo(0).WithMessage("Le prix minimum ne peut pas être négatif.")
            .OverridePropertyName("minPrice");
        RuleFor(q => q.MaxPrice)
            .GreaterThanOrEqualTo(0).WithMessage("Le prix maximum ne peut pas être négatif.")
            .Must((q, max) => max is null || q.MinPrice is null || max >= q.MinPrice)
            .WithMessage("Le prix maximum doit être supérieur ou égal au prix minimum.")
            .OverridePropertyName("maxPrice");
        RuleFor(q => q.Sort)
            .IsInEnum().WithMessage("Tri invalide.")
            .OverridePropertyName("sort");
    }
}

public sealed class GetPublicProductsQueryHandler : IRequestHandler<GetPublicProductsQuery, PagedResult<PublicProductListItemDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;

    public GetPublicProductsQueryHandler(IApplicationDbContext context, IFileStorage storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<PagedResult<PublicProductListItemDto>> Handle(GetPublicProductsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Products.AsNoTracking().Where(p => p.Status == ProductStatus.Active);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(term));
        }

        if (request.CategoryId is { } categoryId)
        {
            var ids = await ProductRules.WithDescendantsAsync(_context, categoryId, cancellationToken);
            query = query.Where(p => p.CategoryId != null && ids.Contains(p.CategoryId.Value));
        }

        if (request.MinPrice is { } min)
        {
            query = query.Where(p => (p.PromoPrice ?? p.Price) >= min);
        }

        if (request.MaxPrice is { } max)
        {
            query = query.Where(p => (p.PromoPrice ?? p.Price) <= max);
        }

        if (request.OnSale == true)
        {
            query = query.Where(p => p.PromoPrice != null);
        }

        // D22: units in Pending orders are not available (all the product's variants together).
        var pendingUnits = _context.OrderItems.Where(i => i.Order.Status == OrderStatus.Pending);

        if (request.InStock == true)
        {
            query = query.Where(p => p.StockQuantity > (pendingUnits.Where(i => i.ProductId == p.Id).Sum(i => (int?)i.Quantity) ?? 0));
        }

        query = request.Sort switch
        {
            PublicProductSort.PriceAsc => query.OrderBy(p => p.PromoPrice ?? p.Price).ThenBy(p => p.Id),
            PublicProductSort.PriceDesc => query.OrderByDescending(p => p.PromoPrice ?? p.Price).ThenBy(p => p.Id),
            PublicProductSort.Name => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
            _ => query.OrderByDescending(p => p.Created).ThenByDescending(p => p.Id),
        };

        var page = await query
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.ShortDescription,
                p.Price,
                p.PromoPrice,
                p.CategoryId,
                CategoryName = p.Category != null ? p.Category.Name : null,
                ThumbnailKey = p.Images.Where(i => i.IsPrimary).Select(i => i.ThumbnailKey).FirstOrDefault(),
                p.StockQuantity,
                Pending = pendingUnits.Where(i => i.ProductId == p.Id).Sum(i => (int?)i.Quantity) ?? 0,
                HasVariants = p.Variants.Any(),
            })
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return new PagedResult<PublicProductListItemDto>(
            [
                .. page.Items.Select(p => new PublicProductListItemDto(
                    p.Id, p.Name, p.ShortDescription, p.Price, p.PromoPrice, p.CategoryId, p.CategoryName,
                    p.ThumbnailKey is null ? null : _storage.GetPublicUrl(p.ThumbnailKey),
                    p.StockQuantity > p.Pending, p.HasVariants)),
            ],
            page.Page, page.PageSize, page.Total);
    }
}

// ─── Product page ────────────────────────────────────────────────────────────────────────────────────

public sealed record GetPublicProductQuery(int Id) : IRequest<PublicProductDto>;

public sealed class GetPublicProductQueryHandler : IRequestHandler<GetPublicProductQuery, PublicProductDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;

    public GetPublicProductQueryHandler(IApplicationDbContext context, IFileStorage storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<PublicProductDto> Handle(GetPublicProductQuery request, CancellationToken cancellationToken)
    {
        // An inactive product, or a product of another shop, answers exactly like a product that does not exist.
        var product = await _context.Products
                          .AsNoTracking()
                          .Include(p => p.Category)
                          .Include(p => p.Variants)
                          .Include(p => p.Images)
                          .FirstOrDefaultAsync(p => p.Id == request.Id && p.Status == ProductStatus.Active, cancellationToken)
                      ?? throw ProductRules.NotFound();

        var unitPrice = product.PromoPrice ?? product.Price;

        // D22: units in Pending orders are not available to other customers.
        var pending = await PendingQuantities.LoadAsync(_context, [product.Id], cancellationToken);

        return new PublicProductDto(
            product.Id,
            product.Name,
            product.ShortDescription,
            product.Description,
            product.Price,
            product.PromoPrice,
            product.CategoryId,
            product.Category?.Name,
            [
                .. product.Images
                    .OrderByDescending(i => i.IsPrimary)
                    .ThenBy(i => i.SortOrder)
                    .ThenBy(i => i.Id)
                    .Select(i => new PublicImageDto(_storage.GetPublicUrl(i.StorageKey), _storage.GetPublicUrl(i.ThumbnailKey), i.Width, i.Height)),
            ],
            [
                .. product.Variants
                    .OrderBy(v => v.Id)
                    .Select(v => new PublicVariantDto(
                        v.Id, v.Label, v.Size, v.Color, v.Material, v.Price ?? unitPrice,
                        PendingQuantities.Available(v.StockQuantity, pending.Of(product.Id, v.Id)))),
            ],
            PendingQuantities.Available(product.StockQuantity, pending.OfProduct(product.Id)));
    }
}
