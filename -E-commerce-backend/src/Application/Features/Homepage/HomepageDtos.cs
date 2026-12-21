using CleanArchitecture.Application.Features.Storefront;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Homepage;

// Home page editor (US-072, D55) and public home page (US-040).

public sealed record HomepageSectionDto(HomepageSectionType Type, bool IsVisible);

/// <summary>Where a slide button leads. CategoryId / ProductId are set for those two kinds only.</summary>
public sealed record HomepageLinkDto(HomepageLinkType Type, int? CategoryId, int? ProductId);

/// <summary>An uploaded banner image (Url: up to 1920 px, ThumbnailUrl: up to 480 px).</summary>
public sealed record HomepageImageDto(int Id, string Url, string ThumbnailUrl, int Width, int Height);

/// <param name="Image">The first (or only) image.</param>
/// <param name="Images">Every image in collage order (1 to 3, the first included).</param>
public sealed record HomepageSlideDto(
    HomepageImageDto Image,
    IReadOnlyList<HomepageImageDto> Images,
    string? Title,
    string? Text,
    string? ButtonLabel,
    HomepageLinkDto? Link,
    HomepageTextPosition TextPosition,
    HomepageImageFocus ImageFocus);

/// <summary>A picked product, with its status so the editor can say when visitors do not see it.</summary>
public sealed record HomepageFeaturedProductDto(
    int ProductId,
    string Name,
    string? ImageUrl,
    decimal Price,
    decimal? PromoPrice,
    ProductStatus Status);

/// <summary>
/// The home page as the editor shows it. IsCustomized: the shop has published its own page. ShowsAutomaticPage: visitors
/// see the automatic page of D23 (never published, or the merchant switched back to it; their own page is kept).
/// Sections: every editable section, in page order, with its visibility.
/// </summary>
public sealed record HomepageEditorDto(
    bool IsCustomized,
    bool ShowsAutomaticPage,
    DateTimeOffset? PublishedAt,
    IReadOnlyList<HomepageSectionDto> Sections,
    IReadOnlyList<HomepageSlideDto> Slides,
    IReadOnlyList<HomepageFeaturedProductDto> FeaturedProducts);

/// <summary>An image of a public slide (several side by side for a collage).</summary>
public sealed record PublicSlideImageDto(string Url, int Width, int Height);

/// <param name="ImageUrl">The first (or only) image; <paramref name="Images"/> has them all, in collage order.</param>
public sealed record PublicHomepageSlideDto(
    string ImageUrl,
    IReadOnlyList<PublicSlideImageDto> Images,
    int Width,
    int Height,
    string? Title,
    string? Text,
    string? ButtonLabel,
    HomepageLinkDto? Link,
    HomepageTextPosition TextPosition,
    HomepageImageFocus ImageFocus);

/// <summary>
/// The public home page: the VISIBLE sections in page order, the slides (empty: the automatic banner is shown) and
/// the featured products visitors may see (active ones, in the merchant's order). Promotions and Nouveautés are read
/// from the catalogue (onSale / newest).
/// </summary>
public sealed record PublicHomepageDto(
    IReadOnlyList<HomepageSectionType> Sections,
    IReadOnlyList<PublicHomepageSlideDto> Slides,
    IReadOnlyList<PublicProductListItemDto> FeaturedProducts);
