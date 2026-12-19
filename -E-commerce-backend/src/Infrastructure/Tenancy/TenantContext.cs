using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Infrastructure.Tenancy;

/// <summary>Scoped (one per request). See <see cref="ITenantContext"/>.</summary>
public sealed class TenantContext : ITenantContext
{
    public int? StoreId { get; private set; }

    public void SetStore(int storeId)
    {
        if (storeId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(storeId), "A shop id must be positive.");
        }

        if (StoreId is not null && StoreId != storeId)
        {
            throw new TenantIsolationException("La boutique de la requête ne peut pas être changée.");
        }

        StoreId = storeId;
    }
}
