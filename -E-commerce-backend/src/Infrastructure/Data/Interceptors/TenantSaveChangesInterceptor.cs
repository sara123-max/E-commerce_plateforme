using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CleanArchitecture.Infrastructure.Data.Interceptors;

/// <summary>Applies <see cref="TenantRules"/> before every save.</summary>
public class TenantSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ITenantContext _tenantContext;

    public TenantSaveChangesInterceptor(ITenantContext tenantContext)
    {
        _tenantContext = tenantContext;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        TenantRules.Apply(eventData.Context, _tenantContext.StoreId);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        TenantRules.Apply(eventData.Context, _tenantContext.StoreId);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}

/// <summary>
/// Write-side tenant isolation (CLAUDE.md §5), checked on every tenant-owned entity being saved:
/// - insert: StoreId is stamped with the current shop; a different StoreId is rejected;
/// - update / delete: only rows of the current shop; StoreId can never change;
/// - no current shop: no tenant-owned row can be written at all.
/// </summary>
public static class TenantRules
{
    public static void Apply(DbContext? context, int? currentStoreId)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var entityName = entry.Metadata.ClrType.Name;

            if (currentStoreId is null)
            {
                throw new TenantIsolationException($"{entityName}: aucune boutique courante, écriture refusée.");
            }

            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.StoreId == 0)
                {
                    entry.Entity.StoreId = currentStoreId.Value;
                }
                else if (entry.Entity.StoreId != currentStoreId)
                {
                    throw new TenantIsolationException($"{entityName}: création refusée dans une autre boutique.");
                }

                continue;
            }

            var storeIdProperty = entry.Property(nameof(ITenantOwned.StoreId));
            var originalStoreId = (int)storeIdProperty.OriginalValue!;

            if (originalStoreId != entry.Entity.StoreId)
            {
                throw new TenantIsolationException($"{entityName}: le StoreId ne peut pas être modifié.");
            }

            if (originalStoreId != currentStoreId)
            {
                throw new TenantIsolationException($"{entityName}: modification refusée sur une autre boutique.");
            }
        }
    }
}
