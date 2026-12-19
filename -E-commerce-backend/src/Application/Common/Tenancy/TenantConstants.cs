namespace CleanArchitecture.Application.Common.Tenancy;

/// <summary>Name of the EF Core query filter that restricts tenant-owned data to the current shop.</summary>
public static class TenantQueryFilter
{
    /// <summary>
    /// Use <c>IgnoreQueryFilters([TenantQueryFilter.Name])</c> ONLY in Super Admin code paths or in the
    /// tenant resolution itself, always with a comment explaining why (CLAUDE.md §5).
    /// </summary>
    public const string Name = "Tenant";
}

/// <summary>Claims carried by the access token (issued in Phase 2).</summary>
public static class TenantClaimTypes
{
    /// <summary>The shop the token was issued for. Never trusted alone: checked against StoreMembers / Customers.</summary>
    public const string StoreId = "store_id";
}
