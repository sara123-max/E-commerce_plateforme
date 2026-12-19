using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// The role of the current user in the current shop, loaded from the database by the tenant
/// resolution on every request (never read from the token). Null for customers, platform
/// accounts outside a support access, and anonymous visitors: they have no shop permission.
/// </summary>
public interface ICurrentMembership
{
    StoreRole? Role { get; }

    /// <summary>
    /// True when the Super Admin works inside this shop through a support access (decision D19):
    /// they get the Owner's permissions and every request is written to the audit log.
    /// </summary>
    bool IsPlatformAdmin { get; }

    /// <summary>
    /// What the team may do in this shop (D39, D40): Full by default; ReadOnly when the trial / subscription is over;
    /// Suspended when the platform suspended the shop. Set only by the tenant resolution.
    /// </summary>
    ShopAccess Access { get; }

    bool HasPermission(string permission) => Role is { } role && RolePermissions.Has(role, permission);

    /// <summary>Called only by the tenant resolution, from the shop's status and subscription read in the database.</summary>
    void SetAccess(ShopAccess access);

    /// <summary>Called only by the tenant resolution, after the membership was verified.</summary>
    void SetRole(StoreRole role);

    /// <summary>Called only by the tenant resolution, after the SuperAdmin role was verified in the database.</summary>
    void SetPlatformAdminAccess();
}
