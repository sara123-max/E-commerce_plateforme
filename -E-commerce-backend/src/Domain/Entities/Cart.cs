using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// The server cart of a signed-in customer (D26): one per customer, in their shop. It stores only WHAT the
/// customer wants (product, variant, quantity) — never a price: prices and stock are always read from the
/// catalogue when the cart is shown and when the order is placed.
/// </summary>
public class Cart : BaseTenantEntity
{
    /// <summary>Different products / variants in one cart.</summary>
    public const int MaxLines = 50;

    // Required by EF Core.
    private Cart()
    {
    }

    public int CustomerId { get; private set; }
    public Customer Customer { get; private set; } = null!;

    public ICollection<CartItem> Items { get; private set; } = new List<CartItem>();

    public static Cart For(Customer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);
        return new Cart { Customer = customer, CustomerId = customer.Id };
    }

    /// <summary>The line of this product / variant, or null.</summary>
    public CartItem? Find(int productId, int? variantId) =>
        Items.FirstOrDefault(i => i.ProductId == productId && i.VariantId == variantId);

    /// <summary>Adds a new line (the caller has checked the product, the variant and the stock).</summary>
    public CartItem AddLine(int productId, int? variantId, int quantity)
    {
        if (Find(productId, variantId) is not null)
        {
            throw new DomainException("Cet article est déjà dans le panier.");
        }

        if (Items.Count >= MaxLines)
        {
            throw new DomainException($"Votre panier contient déjà {MaxLines} articles différents.");
        }

        var item = CartItem.Create(this, productId, variantId, quantity);
        Items.Add(item);
        return item;
    }
}
