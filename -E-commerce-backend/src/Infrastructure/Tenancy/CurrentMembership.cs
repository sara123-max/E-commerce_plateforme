using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Infrastructure.Tenancy;

/// <summary>Scoped (one per request). See <see cref="ICurrentMembership"/>.</summary>
public sealed class CurrentMembership : ICurrentMembership
{
    public StoreRole? Role { get; private set; }

    public bool IsPlatformAdmin { get; private set; }

    public ShopAccess Access { get; private set; } = ShopAccess.Full;

    public void SetAccess(ShopAccess access) => Access = access;

    public void SetRole(StoreRole role)
    {
        if (Role is not null && Role != role)
        {
            throw new TenantIsolationException("Le rôle de la requête ne peut pas être changé.");
        }

        Role = role;
    }

    public void SetPlatformAdminAccess()
    {
        // Full access agreed for the Super Admin (D19): the Owner's permissions, every request audited.
        SetRole(StoreRole.Owner);
        IsPlatformAdmin = true;
    }
}
