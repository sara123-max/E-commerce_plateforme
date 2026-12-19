namespace CleanArchitecture.Domain.Common;

/// <summary>
/// Marks an entity that belongs to exactly one shop (tenant).
/// Every ITenantOwned entity is automatically filtered by the current shop in EF Core queries,
/// and its StoreId is assigned and protected when saving (see Infrastructure tenancy).
/// </summary>
public interface ITenantOwned
{
    /// <summary>Id of the shop (Store) that owns this row. Never trusted from client input.</summary>
    int StoreId { get; set; }
}
