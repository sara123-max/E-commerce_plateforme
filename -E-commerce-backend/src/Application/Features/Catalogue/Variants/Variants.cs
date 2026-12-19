using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Catalogue.Variants;

/// <summary>Variants of a product (US-019): size / colour / material, own SKU, own stock, optional price.</summary>
public sealed record GetVariantsQuery(int ProductId) : IRequest<IReadOnlyList<VariantDto>>;

public sealed record CreateVariantCommand(
    int ProductId, string? Size, string? Color, string? Material, string Sku, decimal? Price, int InitialStock)
    : IRequest<VariantDto>;

/// <summary>Update a variant. Its stock is not part of it (stock movements only).</summary>
public sealed record UpdateVariantCommand(
    int ProductId, int VariantId, string? Size, string? Color, string? Material, string Sku, decimal? Price)
    : IRequest<VariantDto>;

public sealed record DeleteVariantCommand(int ProductId, int VariantId) : IRequest;

internal static class VariantValidation
{
    public static void Common<T>(
        AbstractValidator<T> v,
        Func<T, string?> size, Func<T, string?> color, Func<T, string?> material,
        System.Linq.Expressions.Expression<Func<T, string>> sku,
        System.Linq.Expressions.Expression<Func<T, decimal?>> price)
    {
        v.RuleFor(command => command)
            .Must(command => !string.IsNullOrWhiteSpace(size(command))
                             || !string.IsNullOrWhiteSpace(color(command))
                             || !string.IsNullOrWhiteSpace(material(command)))
            .WithMessage("Indiquez au moins une taille, une couleur ou une matière.")
            .OverridePropertyName("options");
        v.RuleFor(command => command)
            .Must(command => new[] { size(command), color(command), material(command) }
                .All(o => (o?.Trim().Length ?? 0) <= ProductVariant.OptionMaxLength))
            .WithMessage($"Chaque option fait au plus {ProductVariant.OptionMaxLength} caractères.")
            .OverridePropertyName("options");
        v.RuleFor(sku)
            .NotEmpty().WithMessage("La référence (SKU) est obligatoire.")
            .MaximumLength(Product.SkuMaxLength).WithMessage($"La référence est trop longue ({Product.SkuMaxLength} caractères maximum).")
            .OverridePropertyName("sku");
        v.RuleFor(price)
            .GreaterThan(0).WithMessage("Le prix de la variante doit être supérieur à 0 (laissez vide pour le prix du produit).")
            .OverridePropertyName("price");
    }

    public static ResourceNotFoundException NotFound() => new("Cette variante est introuvable.");

    /// <summary>Two variants of a product cannot have the same size + colour + material.</summary>
    public static void EnsureUniqueOptions(Product product, int? exceptVariantId, string? size, string? color, string? material)
    {
        if (product.Variants.Any(v => v.Id != (exceptVariantId ?? 0) && v.HasSameOptionsAs(size, color, material)))
        {
            throw FieldErrors.For("options", "Une variante avec ces options existe déjà pour ce produit.");
        }
    }

    public static async Task<Product> LoadProductAsync(IApplicationDbContext context, int productId, CancellationToken cancellationToken) =>
        await context.Products.Include(p => p.Variants).FirstOrDefaultAsync(p => p.Id == productId, cancellationToken)
        ?? throw ProductRules.NotFound();
}

public sealed class CreateVariantCommandValidator : AbstractValidator<CreateVariantCommand>
{
    public CreateVariantCommandValidator()
    {
        VariantValidation.Common(this, c => c.Size, c => c.Color, c => c.Material, c => c.Sku, c => c.Price);
        RuleFor(c => c.InitialStock)
            .InclusiveBetween(0, 1_000_000).WithMessage("Le stock initial doit être compris entre 0 et 1 000 000.")
            .OverridePropertyName("initialStock");
    }
}

public sealed class UpdateVariantCommandValidator : AbstractValidator<UpdateVariantCommand>
{
    public UpdateVariantCommandValidator() =>
        VariantValidation.Common(this, c => c.Size, c => c.Color, c => c.Material, c => c.Sku, c => c.Price);
}

public sealed class GetVariantsQueryHandler : IRequestHandler<GetVariantsQuery, IReadOnlyList<VariantDto>>
{
    private readonly IApplicationDbContext _context;

    public GetVariantsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<VariantDto>> Handle(GetVariantsQuery request, CancellationToken cancellationToken)
    {
        var product = await _context.Products.AsNoTracking().Include(p => p.Variants)
                          .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken)
                      ?? throw ProductRules.NotFound();

        return [.. product.Variants.OrderBy(v => v.Id).Select(v => ProductMapping.ToVariant(v, product))];
    }
}

public sealed class CreateVariantCommandHandler : IRequestHandler<CreateVariantCommand, VariantDto>
{
    private readonly IApplicationDbContext _context;

    public CreateVariantCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public Task<VariantDto> Handle(CreateVariantCommand request, CancellationToken cancellationToken) =>
        // Variant, its stock movements and the product's total stock change together or not at all.
        _context.ExecuteInTransactionAsync(async () =>
        {
            var product = await VariantValidation.LoadProductAsync(_context, request.ProductId, cancellationToken);

            // Shopify way: the units the product already has (without variant) go to its FIRST variant,
            // so the stock is never lost nor counted twice. Later variants start with their own stock.
            var takenOver = product.Variants.Count == 0 ? product.StockQuantity : 0;

            VariantValidation.EnsureUniqueOptions(product, null, request.Size, request.Color, request.Material);
            await ProductRules.EnsureSkuIsFreeAsync(_context, request.Sku, null, null, cancellationToken);

            var variant = ProductVariant.Create(product, request.Size, request.Color, request.Material, request.Sku, request.Price);
            _context.ProductVariants.Add(variant);

            var movement = variant.SetInitialStock(request.InitialStock);
            if (movement is not null)
            {
                _context.StockMovements.Add(movement);
            }

            if (takenOver > 0)
            {
                _context.StockMovements.Add(variant.TakeOverProductStock(takenOver));
            }

            await CreateProductCommandHandler.SaveAsync(_context, cancellationToken);

            if (takenOver > 0)
            {
                // The product's total becomes "taken over + initial", only if nobody changed it meanwhile
                // (a stock movement at the same moment): otherwise everything is cancelled.
                var updated = await _context.Products
                    .Where(p => p.Id == product.Id && p.StockQuantity == takenOver)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, takenOver + request.InitialStock), cancellationToken);

                if (updated == 0)
                {
                    throw new DomainException("Le stock du produit vient de changer. Réessayez.");
                }
            }
            else if (request.InitialStock > 0)
            {
                // The product's stock is the sum of its variants (atomic SQL update, same transaction).
                await _context.Products
                    .Where(p => p.Id == product.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + request.InitialStock), cancellationToken);
            }

            return ProductMapping.ToVariant(variant, product);
        }, cancellationToken);
}

public sealed class UpdateVariantCommandHandler : IRequestHandler<UpdateVariantCommand, VariantDto>
{
    private readonly IApplicationDbContext _context;

    public UpdateVariantCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<VariantDto> Handle(UpdateVariantCommand request, CancellationToken cancellationToken)
    {
        var product = await VariantValidation.LoadProductAsync(_context, request.ProductId, cancellationToken);
        var variant = product.Variants.FirstOrDefault(v => v.Id == request.VariantId) ?? throw VariantValidation.NotFound();

        VariantValidation.EnsureUniqueOptions(product, variant.Id, request.Size, request.Color, request.Material);
        await ProductRules.EnsureSkuIsFreeAsync(_context, request.Sku, null, variant.Id, cancellationToken);

        variant.SetOptions(request.Size, request.Color, request.Material);
        variant.ChangeSku(request.Sku);
        variant.SetPrice(request.Price);

        await CreateProductCommandHandler.SaveAsync(_context, cancellationToken);

        return ProductMapping.ToVariant(variant, product);
    }
}

public sealed class DeleteVariantCommandHandler : IRequestHandler<DeleteVariantCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteVariantCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteVariantCommand request, CancellationToken cancellationToken)
    {
        var product = await VariantValidation.LoadProductAsync(_context, request.ProductId, cancellationToken);
        var variant = product.Variants.FirstOrDefault(v => v.Id == request.VariantId) ?? throw VariantValidation.NotFound();

        // Stock never disappears silently: it must first leave through a recorded movement.
        if (variant.StockQuantity > 0)
        {
            throw new DomainException(
                $"Cette variante a encore {variant.StockQuantity} unité(s) en stock. Ramenez son stock à 0 avant de la supprimer.");
        }

        _context.ProductVariants.Remove(variant);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
