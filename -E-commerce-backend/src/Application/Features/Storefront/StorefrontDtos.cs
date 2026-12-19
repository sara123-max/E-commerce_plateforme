namespace CleanArchitecture.Application.Features.Storefront;

// Public storefront (Phase 4): only what a visitor may see. Never cost prices, internal notes, SKUs
// of hidden products, or anything about the shop's staff and subscription.

/// <summary>Identity of the shop shown in the storefront header and footer (Module 13, US-040).</summary>
public sealed record StorefrontInfoDto(
    string Name,
    string Subdomain,
    string? Description,
    string? LogoUrl,
    string? Phone,
    string? Email,
    string? Address,
    string Currency);

/// <summary>A category of the shop, with its number of products on sale (the frontend builds the tree).</summary>
public sealed record PublicCategoryDto(int Id, string Name, int? ParentId, int ProductCount);

/// <summary>A product card of the catalogue.</summary>
public sealed record PublicProductListItemDto(
    int Id,
    string Name,
    string? ShortDescription,
    decimal Price,
    decimal? PromoPrice,
    int? CategoryId,
    string? CategoryName,
    string? ImageUrl,
    bool InStock,
    bool HasVariants);

public sealed record PublicImageDto(string Url, string ThumbnailUrl, int Width, int Height);

/// <param name="Price">The price the customer pays for this variant (its own price, else the product's).</param>
/// <param name="Available">Units that can still be ordered (D22).</param>
public sealed record PublicVariantDto(
    int Id,
    string Label,
    string? Size,
    string? Color,
    string? Material,
    decimal Price,
    int Available);

/// <summary>Product page (US-042): price, description, variants, photo gallery and available stock.</summary>
/// <param name="Available">Units that can still be ordered; with variants, the total of the variants.</param>
public sealed record PublicProductDto(
    int Id,
    string Name,
    string? ShortDescription,
    string? Description,
    decimal Price,
    decimal? PromoPrice,
    int? CategoryId,
    string? CategoryName,
    IReadOnlyList<PublicImageDto> Images,
    IReadOnlyList<PublicVariantDto> Variants,
    int Available);

public enum PublicProductSort
{
    Newest = 1,
    PriceAsc = 2,
    PriceDesc = 3,
    Name = 4,
}
