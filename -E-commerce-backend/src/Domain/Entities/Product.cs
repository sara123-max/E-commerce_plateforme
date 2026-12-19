using System.Text.RegularExpressions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A product of a shop's catalogue (spec 4.4.2, US-015..019). Money is decimal(18,3) (D14).
/// The stock quantity is never edited directly: it only changes through stock movements
/// (initial stock here, then the stock service), so the history always explains it.
/// When the product has variants, its stock is the sum of its variants' stock.
/// </summary>
public partial class Product : BaseTenantEntity
{
    public const int NameMaxLength = 200;
    public const int SkuMaxLength = 64;
    public const int ShortDescriptionMaxLength = 500;
    public const int DescriptionMaxLength = 10_000;

    // Required by EF Core.
    private Product()
    {
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Reference, upper-case, unique per shop among products AND variants (US-015).</summary>
    public string Sku { get; private set; } = string.Empty;

    public string? ShortDescription { get; private set; }
    public string? Description { get; private set; }

    public decimal Price { get; private set; }
    /// <summary>Promotional price; never above <see cref="Price"/> (US-016).</summary>
    public decimal? PromoPrice { get; private set; }
    /// <summary>Purchase cost: only shown to roles that edit products (US-016, D20).</summary>
    public decimal? CostPrice { get; private set; }

    public int StockQuantity { get; private set; }
    public int LowStockThreshold { get; private set; } = CatalogueRules.DefaultLowStockThreshold;

    public ProductStatus Status { get; private set; } = ProductStatus.Active;

    public int? CategoryId { get; private set; }
    public Category? Category { get; private set; }

    public ICollection<ProductVariant> Variants { get; private set; } = new List<ProductVariant>();
    public ICollection<ProductImage> Images { get; private set; } = new List<ProductImage>();

    public static Product Create(string name, string sku, decimal price)
    {
        var product = new Product();
        product.Rename(name);
        product.ChangeSku(sku);
        product.SetPricing(price, promoPrice: null, costPrice: null);
        return product;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Le nom du produit est obligatoire.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > NameMaxLength)
        {
            throw new DomainException($"Le nom du produit est trop long ({NameMaxLength} caractères maximum).");
        }

        Name = trimmed;
    }

    public void ChangeSku(string sku) => Sku = NormalizeSku(sku);

    public void Describe(string? shortDescription, string? description)
    {
        ShortDescription = string.IsNullOrWhiteSpace(shortDescription) ? null : shortDescription.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        if (ShortDescription?.Length > ShortDescriptionMaxLength)
        {
            throw new DomainException($"La description courte est trop longue ({ShortDescriptionMaxLength} caractères maximum).");
        }

        if (Description?.Length > DescriptionMaxLength)
        {
            throw new DomainException($"La description est trop longue ({DescriptionMaxLength} caractères maximum).");
        }
    }

    /// <summary>US-016: price &gt; 0; promo price &gt; 0 and not above the price; cost price ≥ 0.</summary>
    public void SetPricing(decimal price, decimal? promoPrice, decimal? costPrice)
    {
        if (price <= 0)
        {
            throw new DomainException("Le prix doit être supérieur à 0.");
        }

        if (promoPrice is not null && (promoPrice <= 0 || promoPrice > price))
        {
            throw new DomainException("Le prix promotionnel doit être supérieur à 0 et ne peut pas dépasser le prix.");
        }

        if (costPrice is < 0)
        {
            throw new DomainException("Le coût d'achat ne peut pas être négatif.");
        }

        Price = price;
        PromoPrice = promoPrice;
        CostPrice = costPrice;
    }

    public void SetLowStockThreshold(int threshold)
    {
        if (threshold < 0)
        {
            throw new DomainException("Le seuil d'alerte ne peut pas être négatif.");
        }

        LowStockThreshold = threshold;
    }

    /// <param name="categoryId">A category of the same shop (checked by the caller; the database enforces it too).</param>
    public void MoveToCategory(int? categoryId) => CategoryId = categoryId;

    public void SetStatus(ProductStatus status) => Status = status;

    /// <summary>
    /// Stock entered when the product is created (US-017). Returns the movement that records it
    /// (saved together with the product), or null for 0.
    /// </summary>
    public StockMovement? SetInitialStock(int quantity)
    {
        if (Id != 0)
        {
            throw new DomainException("Le stock initial ne peut être saisi qu'à la création du produit.");
        }

        if (quantity < 0)
        {
            throw new DomainException("Le stock initial ne peut pas être négatif.");
        }

        if (quantity == 0)
        {
            return null;
        }

        StockQuantity = quantity;
        return StockMovement.Initial(this, variant: null, quantity);
    }

    public StockLevel CurrentStockLevel => LevelFor(StockQuantity, LowStockThreshold);

    /// <summary>Alert level for a quantity (also used for each variant with the product's threshold).</summary>
    public static StockLevel LevelFor(int quantity, int threshold) =>
        quantity <= 0 ? StockLevel.OutOfStock
        : quantity <= threshold ? StockLevel.Low
        : StockLevel.InStock;

    /// <summary>Trims and upper-cases a SKU and checks its format (letters, digits, ".", "-", "_").</summary>
    public static string NormalizeSku(string sku)
    {
        var value = (sku ?? string.Empty).Trim().ToUpperInvariant();

        if (value.Length == 0)
        {
            throw new DomainException("La référence (SKU) est obligatoire.");
        }

        if (value.Length > SkuMaxLength || !SkuPattern().IsMatch(value))
        {
            throw new DomainException(
                $"La référence (SKU) doit contenir 1 à {SkuMaxLength} caractères : lettres, chiffres, points, tirets ou tirets bas.");
        }

        return value;
    }

    [GeneratedRegex("^[A-Z0-9][A-Z0-9._-]*$")]
    private static partial Regex SkuPattern();
}
