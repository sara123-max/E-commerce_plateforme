using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A product picked by the merchant for the "Produits vedettes" section (US-072, D55), at its place. The product
/// belongs to the same shop; deleting the product removes it from the home page. A hidden (inactive) product stays
/// picked but is not shown to visitors until it is active again.
/// </summary>
public class HomepageFeaturedProduct : BaseTenantEntity
{
    // Required by EF Core.
    private HomepageFeaturedProduct()
    {
    }

    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;

    /// <summary>0 = first product of the section.</summary>
    public int Position { get; private set; }

    public static HomepageFeaturedProduct Create(int productId, int position)
    {
        if (productId <= 0)
        {
            throw new DomainException("Choisissez un produit.");
        }

        if (position < 0)
        {
            throw new DomainException("La position d'un produit ne peut pas être négative.");
        }

        return new HomepageFeaturedProduct { ProductId = productId, Position = position };
    }
}
