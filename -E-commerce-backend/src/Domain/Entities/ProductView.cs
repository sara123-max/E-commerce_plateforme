using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A visitor opened a product page (D51). At most one row per product, visitor and shop day, so "views" are unique
/// views: reloading the page does not inflate them. Deleted with the product.
/// </summary>
public class ProductView : BaseEntity, ITenantOwned
{
    // Required by EF Core.
    private ProductView()
    {
    }

    public int StoreId { get; set; }

    public int ProductId { get; private set; }

    public Guid VisitorId { get; private set; }

    /// <summary>The shop's day (its time zone).</summary>
    public DateOnly Day { get; private set; }

    public DateTimeOffset ViewedAt { get; private set; }
}
