using CleanArchitecture.Application.Features.Catalogue.Images;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Catalogue.Products;

/// <summary>A product row of the paginated list. <see cref="ThumbnailUrl"/>: thumbnail of the primary image (null without images).</summary>
public sealed record ProductListItemDto(
    int Id,
    string Name,
    string Sku,
    int? CategoryId,
    string? CategoryName,
    decimal Price,
    decimal? PromoPrice,
    int StockQuantity,
    int LowStockThreshold,
    StockLevel StockLevel,
    ProductStatus Status,
    int VariantCount,
    string? ThumbnailUrl);

public sealed record VariantDto(
    int Id,
    string? Size,
    string? Color,
    string? Material,
    string Label,
    string Sku,
    decimal? Price,
    decimal EffectivePrice,
    int StockQuantity,
    StockLevel StockLevel);

/// <summary>
/// Full product. <see cref="CostPrice"/> is null for roles without products.write (US-016, D20),
/// even when the product has a cost price.
/// </summary>
public sealed record ProductDetailsDto(
    int Id,
    string Name,
    string Sku,
    string? ShortDescription,
    string? Description,
    decimal Price,
    decimal? PromoPrice,
    decimal? CostPrice,
    int StockQuantity,
    int LowStockThreshold,
    StockLevel StockLevel,
    ProductStatus Status,
    int? CategoryId,
    string? CategoryName,
    IReadOnlyList<VariantDto> Variants,
    IReadOnlyList<ProductImageDto> Images,
    DateTimeOffset Created,
    DateTimeOffset LastModified);

/// <summary>Stock filter of the product list (US-017 alerts).</summary>
public enum StockFilter
{
    InStock = 1,
    Low = 2,
    OutOfStock = 3,
}

public enum ProductSort
{
    Newest = 1,
    Name = 2,
    PriceAsc = 3,
    PriceDesc = 4,
    StockAsc = 5,
}
