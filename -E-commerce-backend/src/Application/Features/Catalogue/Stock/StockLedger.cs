using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Catalogue.Stock;

/// <summary>
/// A stock change to apply. <paramref name="Quantity"/>: for In and Out, the number of units entering or
/// leaving (always positive); for Adjustment, the counted stock (the new quantity, ≥ 0).
/// </summary>
public sealed record StockChange(
    int ProductId, int? VariantId, StockMovementType Type, int Quantity, string? Reason, string? Reference);

/// <summary>
/// The ONLY way the stock changes after creation (spec module 9, US-017, US-035). In one transaction it
/// updates the variant (if any) and the product, refusing any negative stock, and writes the movement.
/// The update is a single conditional SQL statement ("stock = stock + n WHERE stock + n >= 0"), so two
/// simultaneous movements can never oversell. Orders reuse it for sales and cancellations (D30).
/// </summary>
public sealed class StockLedger
{
    private readonly IApplicationDbContext _context;

    public StockLedger(IApplicationDbContext context)
    {
        _context = context;
    }

    public Task<StockMovement> ApplyAsync(StockChange change, CancellationToken cancellationToken) =>
        _context.ExecuteInTransactionAsync(() => ApplyInTransactionAsync(change, cancellationToken), cancellationToken);

    /// <summary>
    /// Same as <see cref="ApplyAsync"/>, inside a transaction the caller has already opened — when the stock change
    /// is one part of a bigger operation that must succeed or fail as a whole (an order confirmed with all its
    /// lines, D30). Same safe SQL, same movement line; nothing is committed here.
    /// </summary>
    public Task<StockMovement> ApplyWithinTransactionAsync(StockChange change, CancellationToken cancellationToken)
    {
        if (!_context.InTransaction)
        {
            throw new InvalidOperationException("ApplyWithinTransactionAsync must be called inside ExecuteInTransactionAsync.");
        }

        return ApplyInTransactionAsync(change, cancellationToken);
    }

    private async Task<StockMovement> ApplyInTransactionAsync(StockChange change, CancellationToken cancellationToken)
    {
        if (change.Quantity < 0 || (change.Type != StockMovementType.Adjustment && change.Quantity == 0))
        {
            throw new DomainException("La quantité doit être un nombre entier positif.");
        }

        // Tenant filter: a product or variant of another shop is simply not found.
        var product = await _context.Products
            .Where(p => p.Id == change.ProductId)
            .Select(p => new { p.Id, p.StockQuantity, HasVariants = p.Variants.Any() })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ResourceNotFoundException("Ce produit est introuvable.");

        ProductVariant? variant = null;
        if (change.VariantId is { } variantId)
        {
            variant = await _context.ProductVariants
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == variantId && v.ProductId == product.Id, cancellationToken)
                ?? throw new ResourceNotFoundException("Cette variante est introuvable.");
        }
        else if (product.HasVariants)
        {
            throw new DomainException("Ce produit a des variantes : choisissez la variante dont le stock change.");
        }

        var current = variant?.StockQuantity ?? product.StockQuantity;
        var delta = change.Type switch
        {
            StockMovementType.In => change.Quantity,
            StockMovementType.Out => -change.Quantity,
            _ => change.Quantity - current,
        };

        if (delta == 0)
        {
            throw new DomainException($"Le stock est déjà de {current} : aucun changement à enregistrer.");
        }

        // An adjustment is computed from the stock read above: it only applies if nobody changed it meanwhile.
        var expected = change.Type == StockMovementType.Adjustment ? current : (int?)null;

        int updated;
        if (variant is not null)
        {
            updated = await _context.ProductVariants
                .Where(v => v.Id == variant.Id && v.StockQuantity + delta >= 0 && (expected == null || v.StockQuantity == expected))
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity + delta), cancellationToken);
        }
        else
        {
            updated = await _context.Products
                .Where(p => p.Id == product.Id && p.StockQuantity + delta >= 0 && (expected == null || p.StockQuantity == expected))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + delta), cancellationToken);
        }

        if (updated == 0)
        {
            if (change.Type == StockMovementType.Adjustment)
            {
                throw new DomainException("Le stock a changé pendant votre saisie. Rechargez la page et recommencez.");
            }

            // Read again: another movement may have changed the stock since the first read.
            var left = variant is not null
                ? await _context.ProductVariants.Where(v => v.Id == variant.Id).Select(v => v.StockQuantity).SingleAsync(cancellationToken)
                : await _context.Products.Where(p => p.Id == product.Id).Select(p => p.StockQuantity).SingleAsync(cancellationToken);
            throw new DomainException($"Stock insuffisant : il reste {left} unité(s).");
        }

        // The product's stock is the sum of its variants' stock.
        if (variant is not null)
        {
            await _context.Products
                .Where(p => p.Id == product.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + delta), cancellationToken);
        }

        var stockAfter = variant is not null
            ? await _context.ProductVariants.Where(v => v.Id == variant.Id).Select(v => v.StockQuantity).SingleAsync(cancellationToken)
            : await _context.Products.Where(p => p.Id == product.Id).Select(p => p.StockQuantity).SingleAsync(cancellationToken);

        var movement = StockMovement.Record(
            product.Id, variant, change.Type, delta, stockAfter, change.Reason, change.Reference);
        _context.StockMovements.Add(movement);
        await _context.SaveChangesAsync(cancellationToken);

        return movement;
    }
}
