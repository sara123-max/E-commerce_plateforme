using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Orders;

/// <summary>
/// D22 — the stock is decreased when the merchant CONFIRMS an order (Phase 5). Until then, the units of Pending
/// orders are kept aside: what other customers can still order is stock − units in Pending orders. Computed on the
/// fly (no reservation table), for the current shop only (tenant filter).
/// </summary>
internal sealed class PendingQuantities
{
    private readonly Dictionary<(int ProductId, int? VariantId), int> _units;

    private PendingQuantities(Dictionary<(int ProductId, int? VariantId), int> units)
    {
        _units = units;
    }

    public static async Task<PendingQuantities> LoadAsync(
        IApplicationDbContext context, IReadOnlyCollection<int> productIds, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new PendingQuantities(new Dictionary<(int ProductId, int? VariantId), int>());
        }

        var rows = await context.OrderItems.AsNoTracking()
            .Where(i => i.Order.Status == OrderStatus.Pending && i.ProductId != null && productIds.Contains(i.ProductId.Value))
            .GroupBy(i => new { i.ProductId, i.VariantId })
            .Select(g => new { g.Key.ProductId, g.Key.VariantId, Units = g.Sum(i => i.Quantity) })
            .ToListAsync(cancellationToken);

        return new PendingQuantities(rows.ToDictionary(r => (r.ProductId!.Value, r.VariantId), r => r.Units));
    }

    /// <summary>Units of this product (without option) or of this variant in Pending orders.</summary>
    public int Of(int productId, int? variantId) => _units.GetValueOrDefault((productId, variantId));

    /// <summary>Units of this product in Pending orders, all its variants together.</summary>
    public int OfProduct(int productId) => _units.Where(u => u.Key.ProductId == productId).Sum(u => u.Value);

    /// <summary>Units that can still be ordered (never negative).</summary>
    public static int Available(int stock, int pending) => Math.Max(0, stock - pending);
}
