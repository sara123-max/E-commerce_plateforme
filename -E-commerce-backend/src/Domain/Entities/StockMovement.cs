using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// One line of a product's stock history (spec module 9, US-017, US-035). Never modified after it is
/// written. Quantity is signed (+ entry, − exit); StockAfter is the stock of the product (or of the
/// variant) right after the movement. Created / CreatedBy (audit columns) give the date and the user.
/// The Orders phase reuses the same ledger for sales (Out) and cancellations (In) with a Reference.
/// </summary>
public class StockMovement : BaseTenantEntity
{
    public const int ReasonMaxLength = 300;
    public const int ReferenceMaxLength = 100;
    public const int VariantLabelMaxLength = 160;

    // Required by EF Core.
    private StockMovement()
    {
    }

    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;

    /// <summary>Null for a product without variants. Kept as a label if the variant is deleted later.</summary>
    public int? VariantId { get; private set; }
    public ProductVariant? Variant { get; private set; }
    public string? VariantLabel { get; private set; }

    public StockMovementType Type { get; private set; }
    public int Quantity { get; private set; }
    public int StockAfter { get; private set; }

    public string? Reason { get; private set; }
    /// <summary>Document behind the movement (supplier delivery, order number later).</summary>
    public string? Reference { get; private set; }

    /// <param name="quantity">Signed change: positive for In, negative for Out, either sign for Adjustment.</param>
    public static StockMovement Record(
        int productId, ProductVariant? variant, StockMovementType type, int quantity, int stockAfter,
        string? reason, string? reference)
    {
        Validate(type, quantity, stockAfter);

        return new StockMovement
        {
            ProductId = productId,
            VariantId = variant?.Id,
            VariantLabel = Truncate(variant?.Label, VariantLabelMaxLength),
            Type = type,
            Quantity = quantity,
            StockAfter = stockAfter,
            Reason = Clean(reason, ReasonMaxLength, "Le motif"),
            Reference = Clean(reference, ReferenceMaxLength, "La référence"),
        };
    }

    /// <summary>Initial stock of a new product or variant (saved in the same transaction).</summary>
    internal static StockMovement Initial(Product product, ProductVariant? variant, int quantity)
    {
        Validate(StockMovementType.In, quantity, quantity);

        return new StockMovement
        {
            Product = product,
            Variant = variant,
            VariantLabel = Truncate(variant?.Label, VariantLabelMaxLength),
            Type = StockMovementType.In,
            Quantity = quantity,
            StockAfter = quantity,
            Reason = "Stock initial",
        };
    }

    /// <summary>
    /// The first variant of a product that already had stock takes that stock over (like Shopify's default
    /// variant becoming the first real one). The product's total does not change; this line says where it went.
    /// </summary>
    internal static StockMovement TransferredFromProduct(Product product, ProductVariant variant, int quantity, int stockAfter)
    {
        Validate(StockMovementType.Adjustment, quantity, stockAfter);

        return new StockMovement
        {
            Product = product,
            Variant = variant,
            VariantLabel = Truncate(variant.Label, VariantLabelMaxLength),
            Type = StockMovementType.Adjustment,
            Quantity = quantity,
            StockAfter = stockAfter,
            Reason = "Stock du produit attribué à sa première variante",
        };
    }

    private static void Validate(StockMovementType type, int quantity, int stockAfter)
    {
        if (quantity == 0)
        {
            throw new DomainException("La quantité d'un mouvement de stock ne peut pas être 0.");
        }

        if (type == StockMovementType.In && quantity < 0)
        {
            throw new DomainException("Une entrée de stock doit avoir une quantité positive.");
        }

        if (type == StockMovementType.Out && quantity > 0)
        {
            throw new DomainException("Une sortie de stock doit avoir une quantité négative.");
        }

        if (stockAfter < 0)
        {
            throw new DomainException("Le stock ne peut pas devenir négatif.");
        }
    }

    private static string? Clean(string? value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{label} est trop long ({maxLength} caractères maximum).");
        }

        return trimmed;
    }

    private static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : value[..maxLength];
}
