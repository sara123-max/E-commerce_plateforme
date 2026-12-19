using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>One line of a cart: a product (and its variant when it has options) and a quantity. No price (D26).</summary>
public class CartItem : BaseTenantEntity
{
    /// <summary>Units of one product / variant in a cart.</summary>
    public const int MaxQuantity = 99;

    // Required by EF Core.
    private CartItem()
    {
    }

    public int CartId { get; private set; }
    public Cart Cart { get; private set; } = null!;

    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;

    public int? VariantId { get; private set; }
    public ProductVariant? Variant { get; private set; }

    public int Quantity { get; private set; }

    internal static CartItem Create(Cart cart, int productId, int? variantId, int quantity)
    {
        var item = new CartItem { Cart = cart, CartId = cart.Id, ProductId = productId, VariantId = variantId };
        item.SetQuantity(quantity);
        return item;
    }

    public void SetQuantity(int quantity)
    {
        if (quantity is < 1 or > MaxQuantity)
        {
            throw new DomainException($"La quantité doit être comprise entre 1 et {MaxQuantity}.");
        }

        Quantity = quantity;
    }
}
