namespace CleanArchitecture.Domain.Common;

/// <summary>
/// Base class for audited entities that belong to a single shop.
/// StoreId is set by the persistence layer from the current tenant context;
/// application code should not assign it from request data.
/// </summary>
public abstract class BaseTenantEntity : BaseAuditableEntity, ITenantOwned
{
    public int StoreId { get; set; }
}
