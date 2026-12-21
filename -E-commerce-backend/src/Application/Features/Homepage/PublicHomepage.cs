using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Storefront;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Homepage;

/// <summary>
/// The public home page of the shop of the current address (US-040, D55). Only what visitors may see: visible
/// sections, slides, and ACTIVE featured products. A slide button whose category or product no longer exists or is
/// hidden leads to the catalogue instead. When the merchant switched back to the automatic page, its sections are sent
/// without slides or featured products (their own page stays saved).
/// </summary>
public sealed record GetPublicHomepageQuery : IRequest<PublicHomepageDto>;

public sealed class GetPublicHomepageQueryHandler : IRequestHandler<GetPublicHomepageQuery, PublicHomepageDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IFileStorage _storage;

    public GetPublicHomepageQueryHandler(IApplicationDbContext context, ITenantContext tenant, IFileStorage storage)
    {
        _context = context;
        _tenant = tenant;
        _storage = storage;
    }

    public async Task<PublicHomepageDto> Handle(GetPublicHomepageQuery request, CancellationToken cancellationToken)
    {
        if (await HomepageSupport.UsesAutomaticPageAsync(_context, _tenant.RequiredStoreId, cancellationToken))
        {
            return new PublicHomepageDto([.. HomepageRules.DefaultLayout.Select(s => s.Type)], [], []);
        }

        var (_, sections) = await HomepageSupport.SectionsAsync(_context, cancellationToken);
        var visible = sections.Where(s => s.IsVisible).Select(s => s.Type).ToList();

        IReadOnlyList<PublicHomepageSlideDto> slides = visible.Contains(HomepageSectionType.Slider)
            ? await SlidesAsync(cancellationToken)
            : [];

        IReadOnlyList<PublicProductListItemDto> featured = visible.Contains(HomepageSectionType.FeaturedProducts)
            ? await FeaturedAsync(cancellationToken)
            : [];

        return new PublicHomepageDto(visible, slides, featured);
    }

    private async Task<IReadOnlyList<PublicHomepageSlideDto>> SlidesAsync(CancellationToken cancellationToken)
    {
        var slides = await _context.HomepageSlides
            .AsNoTracking()
            .Include(s => s.Image)
            .Include(s => s.Image2)
            .Include(s => s.Image3)
            .OrderBy(s => s.Position)
            .ToListAsync(cancellationToken);

        var categoryIds = slides.Where(s => s.LinkCategoryId is not null).Select(s => s.LinkCategoryId!.Value).ToList();
        var productIds = slides.Where(s => s.LinkProductId is not null).Select(s => s.LinkProductId!.Value).ToList();

        var categories = await _context.Categories
            .Where(c => categoryIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);
        var products = await _context.Products
            .Where(p => productIds.Contains(p.Id) && p.Status == ProductStatus.Active)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        return
        [
            .. slides.Select(s => new PublicHomepageSlideDto(
                _storage.GetPublicUrl(s.Image.StorageKey),
                [.. s.ImagesInOrder().Select(i => new PublicSlideImageDto(_storage.GetPublicUrl(i.StorageKey), i.Width, i.Height))],
                s.Image.Width, s.Image.Height, s.Title, s.Text, s.ButtonLabel,
                PublicLink(s, categories, products), s.TextPosition, s.ImageFocus)),
        ];
    }

    private static HomepageLinkDto? PublicLink(HomepageSlide slide, List<int> categories, List<int> products) =>
        slide.LinkType switch
        {
            null => null,
            HomepageLinkType.Category when !categories.Contains(slide.LinkCategoryId ?? 0) =>
                new HomepageLinkDto(HomepageLinkType.Catalogue, null, null),
            HomepageLinkType.Product when !products.Contains(slide.LinkProductId ?? 0) =>
                new HomepageLinkDto(HomepageLinkType.Catalogue, null, null),
            { } type => new HomepageLinkDto(type, slide.LinkCategoryId, slide.LinkProductId),
        };

    private async Task<IReadOnlyList<PublicProductListItemDto>> FeaturedAsync(CancellationToken cancellationToken)
    {
        // D22: units in Pending orders are not available (all the product's variants together).
        var pendingUnits = _context.OrderItems.Where(i => i.Order.Status == OrderStatus.Pending);

        var rows = await _context.HomepageFeaturedProducts
            .AsNoTracking()
            .Where(f => f.Product.Status == ProductStatus.Active)
            .OrderBy(f => f.Position)
            .Select(f => new
            {
                f.Product.Id,
                f.Product.Name,
                f.Product.ShortDescription,
                f.Product.Price,
                f.Product.PromoPrice,
                f.Product.CategoryId,
                CategoryName = f.Product.Category != null ? f.Product.Category.Name : null,
                ThumbnailKey = f.Product.Images.Where(i => i.IsPrimary).Select(i => i.ThumbnailKey).FirstOrDefault(),
                f.Product.StockQuantity,
                Pending = pendingUnits.Where(i => i.ProductId == f.ProductId).Sum(i => (int?)i.Quantity) ?? 0,
                HasVariants = f.Product.Variants.Any(),
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(p => new PublicProductListItemDto(
                p.Id, p.Name, p.ShortDescription, p.Price, p.PromoPrice, p.CategoryId, p.CategoryName,
                p.ThumbnailKey is null ? null : _storage.GetPublicUrl(p.ThumbnailKey),
                p.StockQuantity > p.Pending, p.HasVariants)),
        ];
    }
}
