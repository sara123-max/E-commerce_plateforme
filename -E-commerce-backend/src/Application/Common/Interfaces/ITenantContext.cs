namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// The shop (tenant) of the current request, resolved SERVER-SIDE (CLAUDE.md §5):
/// from the authenticated user's store_id claim checked against their membership, or from the
/// storefront subdomain. Every tenant-owned query and save is restricted to this shop.
/// When no shop is set, tenant-owned data is invisible and cannot be saved (fail-closed).
/// </summary>
public interface ITenantContext
{
    int? StoreId { get; }

    bool HasStore => StoreId is not null;

    /// <summary>The current shop, or an exception when there is none.</summary>
    int RequiredStoreId => StoreId
        ?? throw new Exceptions.TenantIsolationException("Aucune boutique n'est sélectionnée pour cette requête.");

    /// <summary>
    /// Sets the current shop. Only call it with an id the SERVER has verified (tenant resolution,
    /// a shop just created, or a Super Admin acting on a shop after an authorization check) —
    /// never with an id read from the request. A request cannot switch to another shop.
    /// </summary>
    void SetStore(int storeId);
}
