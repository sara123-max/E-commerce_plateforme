using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Application.Features.Subscriptions;

namespace CleanArchitecture.Application.Features.Catalogue.Products;

/// <summary>Create a product (US-015..017). The initial stock is recorded as a stock movement.</summary>
public sealed record CreateProductCommand(
    string Name,
    string Sku,
    string? ShortDescription,
    string? Description,
    decimal Price,
    decimal? PromoPrice,
    decimal? CostPrice,
    int InitialStock,
    int LowStockThreshold,
    int? CategoryId,
    ProductStatus Status) : IRequest<ProductDetailsDto>;

/// <summary>Update a product. The stock is NOT part of it: it only changes through stock movements.</summary>
public sealed record UpdateProductCommand(
    int Id,
    string Name,
    string Sku,
    string? ShortDescription,
    string? Description,
    decimal Price,
    decimal? PromoPrice,
    decimal? CostPrice,
    int LowStockThreshold,
    int? CategoryId,
    ProductStatus Status) : IRequest<ProductDetailsDto>;

internal static class ProductValidation
{
    public const int MaxInitialStock = 1_000_000;

    /// <summary>The same rules as the domain, reported per field before anything is saved.</summary>
    public static void Common<T>(
        AbstractValidator<T> v,
        System.Linq.Expressions.Expression<Func<T, string>> name,
        System.Linq.Expressions.Expression<Func<T, string>> sku,
        System.Linq.Expressions.Expression<Func<T, string?>> shortDescription,
        System.Linq.Expressions.Expression<Func<T, string?>> description,
        System.Linq.Expressions.Expression<Func<T, decimal>> price,
        Func<T, decimal> priceValue,
        System.Linq.Expressions.Expression<Func<T, decimal?>> promo,
        System.Linq.Expressions.Expression<Func<T, decimal?>> cost,
        System.Linq.Expressions.Expression<Func<T, int>> threshold,
        System.Linq.Expressions.Expression<Func<T, ProductStatus>> status)
    {
        v.RuleFor(name)
            .NotEmpty().WithMessage("Le nom du produit est obligatoire.")
            .MaximumLength(Product.NameMaxLength).WithMessage($"Le nom est trop long ({Product.NameMaxLength} caractères maximum).")
            .OverridePropertyName("name");
        v.RuleFor(sku)
            .NotEmpty().WithMessage("La référence (SKU) est obligatoire.")
            .MaximumLength(Product.SkuMaxLength).WithMessage($"La référence est trop longue ({Product.SkuMaxLength} caractères maximum).")
            .Matches("^\\s*[A-Za-z0-9][A-Za-z0-9._-]*\\s*$")
            .WithMessage("La référence ne peut contenir que des lettres, chiffres, points, tirets et tirets bas.")
            .OverridePropertyName("sku");
        v.RuleFor(shortDescription)
            .MaximumLength(Product.ShortDescriptionMaxLength)
            .WithMessage($"La description courte est trop longue ({Product.ShortDescriptionMaxLength} caractères maximum).")
            .OverridePropertyName("shortDescription");
        v.RuleFor(description)
            .MaximumLength(Product.DescriptionMaxLength)
            .WithMessage($"La description est trop longue ({Product.DescriptionMaxLength} caractères maximum).")
            .OverridePropertyName("description");
        v.RuleFor(price)
            .GreaterThan(0).WithMessage("Le prix doit être supérieur à 0.")
            .OverridePropertyName("price");
        v.RuleFor(promo)
            .GreaterThan(0).WithMessage("Le prix promotionnel doit être supérieur à 0.")
            .Must((command, value) => value is null || value <= priceValue(command))
            .WithMessage("Le prix promotionnel ne peut pas dépasser le prix.")
            .OverridePropertyName("promoPrice");
        v.RuleFor(cost)
            .GreaterThanOrEqualTo(0).WithMessage("Le coût d'achat ne peut pas être négatif.")
            .OverridePropertyName("costPrice");
        v.RuleFor(threshold)
            .GreaterThanOrEqualTo(0).WithMessage("Le seuil d'alerte ne peut pas être négatif.")
            .OverridePropertyName("lowStockThreshold");
        v.RuleFor(status)
            .IsInEnum().WithMessage("Statut invalide.")
            .OverridePropertyName("status");
    }
}

public sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        ProductValidation.Common(this, c => c.Name, c => c.Sku, c => c.ShortDescription, c => c.Description, c => c.Price,
            c => c.Price, c => c.PromoPrice, c => c.CostPrice, c => c.LowStockThreshold, c => c.Status);

        RuleFor(c => c.InitialStock)
            .InclusiveBetween(0, ProductValidation.MaxInitialStock)
            .WithMessage("Le stock initial doit être compris entre 0 et 1 000 000.")
            .OverridePropertyName("initialStock");
    }
}

public sealed class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator() =>
        ProductValidation.Common(this, c => c.Name, c => c.Sku, c => c.ShortDescription, c => c.Description, c => c.Price,
            c => c.Price, c => c.PromoPrice, c => c.CostPrice, c => c.LowStockThreshold, c => c.Status);
}

public sealed class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, ProductDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly PlanLimits _limits;

    public CreateProductCommandHandler(IApplicationDbContext context, IFileStorage storage, PlanLimits limits)
    {
        _context = context;
        _storage = storage;
        _limits = limits;
    }

    public async Task<ProductDetailsDto> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        // US-055 / D20: the plan's product limit. Counted and inserted under the shop's "limits" lock, in one transaction,
        // so two simultaneous creations cannot both take the last place.
        var productId = await _context.ExecuteInTransactionAsync(async () =>
        {
            await _context.AcquireShopLockAsync(ShopLock.Limits, cancellationToken);
            await _limits.EnsureCanAddProductAsync(cancellationToken);
            await ProductRules.EnsureSkuIsFreeAsync(_context, request.Sku, null, null, cancellationToken);
            await ProductRules.EnsureCategoryExistsAsync(_context, request.CategoryId, cancellationToken);

            var product = Product.Create(request.Name, request.Sku, request.Price);
            product.Describe(request.ShortDescription, request.Description);
            product.SetPricing(request.Price, request.PromoPrice, request.CostPrice);
            product.SetLowStockThreshold(request.LowStockThreshold);
            product.MoveToCategory(request.CategoryId);
            product.SetStatus(request.Status);

            _context.Products.Add(product);

            // Same SaveChanges = same transaction: the product and its "Stock initial" movement exist together.
            var initialMovement = product.SetInitialStock(request.InitialStock);
            if (initialMovement is not null)
            {
                _context.StockMovements.Add(initialMovement);
            }

            await SaveAsync(_context, cancellationToken);
            return product.Id;
        }, cancellationToken);

        return await ProductLoader.DetailsAsync(_context, _storage, productId, canSeeCost: true, cancellationToken);
    }

    /// <summary>Two simultaneous requests with the same SKU: the unique index keeps only one.</summary>
    internal static async Task SaveAsync(IApplicationDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw FieldErrors.For("sku", "Cette référence (SKU) est déjà utilisée dans votre boutique.");
        }
    }
}

public sealed class UpdateProductCommandHandler : IRequestHandler<UpdateProductCommand, ProductDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;

    public UpdateProductCommandHandler(IApplicationDbContext context, IFileStorage storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<ProductDetailsDto> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
                      ?? throw ProductRules.NotFound();

        await ProductRules.EnsureSkuIsFreeAsync(_context, request.Sku, product.Id, null, cancellationToken);
        await ProductRules.EnsureCategoryExistsAsync(_context, request.CategoryId, cancellationToken);

        product.Rename(request.Name);
        product.ChangeSku(request.Sku);
        product.Describe(request.ShortDescription, request.Description);
        product.SetPricing(request.Price, request.PromoPrice, request.CostPrice);
        product.SetLowStockThreshold(request.LowStockThreshold);
        product.MoveToCategory(request.CategoryId);
        product.SetStatus(request.Status);

        await CreateProductCommandHandler.SaveAsync(_context, cancellationToken);

        return await ProductLoader.DetailsAsync(_context, _storage, product.Id, canSeeCost: true, cancellationToken);
    }
}

internal static class ProductLoader
{
    public static async Task<ProductDetailsDto> DetailsAsync(
        IApplicationDbContext context, IFileStorage storage, int productId, bool canSeeCost, CancellationToken cancellationToken)
    {
        var product = await context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .FirstAsync(p => p.Id == productId, cancellationToken);

        return ProductMapping.ToDetails(product, canSeeCost, storage);
    }
}
