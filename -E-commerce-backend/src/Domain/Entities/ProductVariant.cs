using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A variant of a product (US-019): size, colour and/or material, its own SKU, its own stock and an
/// optional price. Belongs to a product of the same shop (composite foreign key).
/// </summary>
public class ProductVariant : BaseTenantEntity
{
    public const int OptionMaxLength = 50;

    // Required by EF Core.
    private ProductVariant()
    {
    }

    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;

    public string? Size { get; private set; }
    public string? Color { get; private set; }
    public string? Material { get; private set; }

    /// <summary>Unique per shop among products and variants.</summary>
    public string Sku { get; private set; } = string.Empty;

    /// <summary>Optional price of this variant; the product's price applies when null.</summary>
    public decimal? Price { get; private set; }

    public int StockQuantity { get; private set; }

    public static ProductVariant Create(Product product, string? size, string? color, string? material, string sku, decimal? price)
    {
        ArgumentNullException.ThrowIfNull(product);

        var variant = new ProductVariant { Product = product, ProductId = product.Id };
        variant.SetOptions(size, color, material);
        variant.ChangeSku(sku);
        variant.SetPrice(price);
        return variant;
    }

    /// <summary>At least one of size, colour or material is required.</summary>
    public void SetOptions(string? size, string? color, string? material)
    {
        var s = Clean(size, "La taille");
        var c = Clean(color, "La couleur");
        var m = Clean(material, "La matière");

        if (s is null && c is null && m is null)
        {
            throw new DomainException("Indiquez au moins une taille, une couleur ou une matière.");
        }

        Size = s;
        Color = c;
        Material = m;
    }

    public void ChangeSku(string sku) => Sku = Product.NormalizeSku(sku);

    public void SetPrice(decimal? price)
    {
        if (price is <= 0)
        {
            throw new DomainException("Le prix de la variante doit être supérieur à 0 (laissez vide pour le prix du produit).");
        }

        Price = price;
    }

    /// <summary>Stock entered when the variant is created. Returns the movement that records it, or null for 0.</summary>
    public StockMovement? SetInitialStock(int quantity)
    {
        if (Id != 0)
        {
            throw new DomainException("Le stock initial ne peut être saisi qu'à la création de la variante.");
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
        return StockMovement.Initial(Product, this, quantity);
    }

    /// <summary>
    /// First variant of a product that already has <paramref name="productStock"/> units without variant: the
    /// variant takes them over (Shopify way: the product's hidden "default" variant becomes the first real one).
    /// Call after <see cref="SetInitialStock"/>. Returns the movement that records where the units went.
    /// </summary>
    public StockMovement TakeOverProductStock(int productStock)
    {
        if (Id != 0)
        {
            throw new DomainException("Seule une nouvelle variante peut reprendre le stock du produit.");
        }

        if (productStock <= 0)
        {
            throw new DomainException("Le produit n'a pas de stock à attribuer à la variante.");
        }

        StockQuantity += productStock;
        return StockMovement.TransferredFromProduct(Product, this, productStock, StockQuantity);
    }

    /// <summary>"M / Rouge / Coton": the options that are set, in a fixed order.</summary>
    public string Label => string.Join(" / ", new[] { Size, Color, Material }.Where(v => v is not null));

    /// <summary>Same options, ignoring case and spaces (two variants of a product can't share them).</summary>
    public bool HasSameOptionsAs(string? size, string? color, string? material) =>
        Same(Size, size) && Same(Color, color) && Same(Material, material);

    private static bool Same(string? a, string? b) =>
        string.Equals(a?.Trim() ?? string.Empty, b?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

    private static string? Clean(string? value, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > OptionMaxLength)
        {
            throw new DomainException($"{label} est trop longue ({OptionMaxLength} caractères maximum).");
        }

        return trimmed;
    }
}
