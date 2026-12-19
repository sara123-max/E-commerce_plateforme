using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// One line of an order: a COPY of the product as it was sold (name, option, reference, unit price). The links to
/// the product and variant are kept for the stock (D22) and become empty if they are deleted later.
/// </summary>
public class OrderItem : BaseTenantEntity
{
    public const int VariantLabelMaxLength = 160;

    // Required by EF Core.
    private OrderItem()
    {
    }

    public int OrderId { get; private set; }
    public Order Order { get; private set; } = null!;

    public int? ProductId { get; private set; }
    public int? VariantId { get; private set; }

    public string ProductName { get; private set; } = string.Empty;
    public string? VariantLabel { get; private set; }
    public string Sku { get; private set; } = string.Empty;

    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal LineTotal { get; private set; }

    public static OrderItem Create(
        int productId, int? variantId, string productName, string? variantLabel, string sku, decimal unitPrice, int quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainException("La quantité doit être supérieure à 0.");
        }

        if (unitPrice <= 0)
        {
            throw new DomainException("Le prix doit être supérieur à 0.");
        }

        return new OrderItem
        {
            ProductId = productId,
            VariantId = variantId,
            ProductName = productName,
            VariantLabel = string.IsNullOrWhiteSpace(variantLabel) ? null : variantLabel,
            Sku = sku,
            UnitPrice = unitPrice,
            Quantity = quantity,
            LineTotal = unitPrice * quantity,
        };
    }
}
