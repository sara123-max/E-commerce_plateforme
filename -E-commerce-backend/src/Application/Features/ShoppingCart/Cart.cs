using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;
using ValidationException = CleanArchitecture.Application.Common.Exceptions.ValidationException;

namespace CleanArchitecture.Application.Features.ShoppingCart;

// The signed-in customer's server cart (D26), in the shop of the address. Every query goes through the tenant
// filter AND is limited to the current customer's cart. Prices and stock are ALWAYS read from the catalogue.

/// <param name="UnitPrice">Price paid today: the variant's own price, else the promotional price, else the price.</param>
/// <param name="Available">Units that can be ordered now.</param>
/// <param name="Problem">Why this line cannot be ordered as it is (null = OK).</param>
public sealed record CartLineDto(
    int Id, int ProductId, int? VariantId, string Name, string? VariantLabel, string? ImageUrl,
    decimal UnitPrice, int Quantity, int Available, decimal LineTotal, string? Problem);

/// <param name="ItemCount">Total units (for the cart badge).</param>
/// <param name="Subtotal">Total of the lines that can be ordered (delivery fee not included).</param>
/// <param name="CanCheckout">The cart is not empty and no line has a problem.</param>
public sealed record CartDto(IReadOnlyList<CartLineDto> Lines, int ItemCount, decimal Subtotal, bool CanCheckout);

/// <summary>Result of moving the browser cart into the server cart: the cart, and what could not be added as asked.</summary>
public sealed record CartMergeResultDto(CartDto Cart, IReadOnlyList<string> Notices);

internal static class CartRules
{
    public static ResourceNotFoundException LineNotFound() => new("Cet article n'est pas dans votre panier.");

    /// <summary>
    /// Checks that the product can be put in a cart (active, of this shop; variant of THIS product when it has
    /// options) and returns the units available.
    /// </summary>
    public static async Task<int> AvailableAsync(
        IApplicationDbContext context, int productId, int? variantId, CancellationToken cancellationToken)
    {
        var product = await context.Products.AsNoTracking()
                          .Where(p => p.Id == productId && p.Status == ProductStatus.Active)
                          .Select(p => new
                          {
                              p.Id,
                              p.StockQuantity,
                              Variants = p.Variants.Select(v => new { v.Id, v.StockQuantity }).ToList(),
                          })
                          .FirstOrDefaultAsync(cancellationToken)
                      ?? throw ProductRules.NotFound();

        // D22: units already in Pending orders are not available to anyone else.
        var pending = await PendingQuantities.LoadAsync(context, [product.Id], cancellationToken);

        if (product.Variants.Count > 0)
        {
            if (variantId is null)
            {
                throw FieldErrors.For("variantId", "Choisissez une option (taille, couleur…).");
            }

            var variant = product.Variants.FirstOrDefault(v => v.Id == variantId)
                          ?? throw FieldErrors.For("variantId", "Cette option n'existe pas pour ce produit.");
            return PendingQuantities.Available(variant.StockQuantity, pending.Of(product.Id, variant.Id));
        }

        if (variantId is not null)
        {
            throw FieldErrors.For("variantId", "Ce produit n'a pas d'options.");
        }

        return PendingQuantities.Available(product.StockQuantity, pending.Of(product.Id, null));
    }

    public static void EnsureStock(int quantity, int available)
    {
        if (available <= 0)
        {
            throw new DomainException("Ce produit est en rupture de stock.");
        }

        if (quantity > available)
        {
            throw new DomainException($"Il ne reste que {available} unité(s) en stock.");
        }
    }

    public static async Task<Cart> GetOrCreateAsync(IApplicationDbContext context, Customer customer, CancellationToken cancellationToken)
    {
        var cart = await context.Carts.Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.CustomerId == customer.Id, cancellationToken);

        if (cart is null)
        {
            cart = Cart.For(customer); // StoreId is set from the current shop by the persistence layer
            context.Carts.Add(cart);
        }

        return cart;
    }

    /// <summary>The cart as the customer sees it, with today's prices and stock.</summary>
    public static async Task<CartDto> ViewAsync(
        IApplicationDbContext context, IFileStorage storage, int customerId, CancellationToken cancellationToken)
    {
        var rows = await context.CartItems.AsNoTracking()
            .Where(i => i.Cart.CustomerId == customerId)
            .OrderBy(i => i.Id)
            .Select(i => new
            {
                i.Id,
                i.ProductId,
                i.VariantId,
                i.Quantity,
                i.Product.Name,
                i.Product.Price,
                i.Product.PromoPrice,
                i.Product.Status,
                ProductStock = i.Product.StockQuantity,
                HasVariants = i.Product.Variants.Any(),
                ThumbnailKey = i.Product.Images.Where(m => m.IsPrimary).Select(m => m.ThumbnailKey).FirstOrDefault(),
                VariantPrice = i.Variant != null ? i.Variant.Price : null,
                VariantStock = i.Variant != null ? i.Variant.StockQuantity : 0,
                Size = i.Variant != null ? i.Variant.Size : null,
                Color = i.Variant != null ? i.Variant.Color : null,
                Material = i.Variant != null ? i.Variant.Material : null,
            })
            .ToListAsync(cancellationToken);

        // D22: units already in Pending orders are not available.
        var pending = await PendingQuantities.LoadAsync(context, [.. rows.Select(r => r.ProductId).Distinct()], cancellationToken);

        var lines = rows.Select(r =>
        {
            var unitPrice = r.VariantPrice ?? r.PromoPrice ?? r.Price;
            var available = PendingQuantities.Available(
                r.VariantId is null ? r.ProductStock : r.VariantStock, pending.Of(r.ProductId, r.VariantId));
            var label = r.VariantId is null ? null : string.Join(" / ", new[] { r.Size, r.Color, r.Material }.Where(v => v is not null));

            string? problem =
                r.Status != ProductStatus.Active ? "Ce produit n'est plus disponible."
                : r.HasVariants && r.VariantId is null ? "Choisissez une option pour ce produit."
                : available == 0 ? "Ce produit est en rupture de stock."
                : r.Quantity > available ? $"Il ne reste que {available} unité(s) en stock."
                : null;

            return new CartLineDto(
                r.Id, r.ProductId, r.VariantId, r.Name, label,
                r.ThumbnailKey is null ? null : storage.GetPublicUrl(r.ThumbnailKey),
                unitPrice, r.Quantity, available, unitPrice * r.Quantity, problem);
        }).ToList();

        return new CartDto(
            lines,
            lines.Sum(l => l.Quantity),
            lines.Where(l => l.Problem is null).Sum(l => l.LineTotal),
            lines.Count > 0 && lines.All(l => l.Problem is null));
    }
}

// ─── Read ────────────────────────────────────────────────────────────────────────────────────────────

public sealed record GetMyCartQuery : IRequest<CartDto>;

public sealed class GetMyCartQueryHandler : IRequestHandler<GetMyCartQuery, CartDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly CurrentCustomer _currentCustomer;

    public GetMyCartQueryHandler(IApplicationDbContext context, IFileStorage storage, CurrentCustomer currentCustomer)
    {
        _context = context;
        _storage = storage;
        _currentCustomer = currentCustomer;
    }

    public async Task<CartDto> Handle(GetMyCartQuery request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);
        return await CartRules.ViewAsync(_context, _storage, customer.Id, cancellationToken);
    }
}

// ─── Add ─────────────────────────────────────────────────────────────────────────────────────────────

/// <summary>Adds units of a product (and its variant) to the cart; the same product again adds to its line.</summary>
public sealed record AddToCartCommand(int ProductId, int? VariantId, int Quantity) : IRequest<CartDto>;

public sealed class AddToCartCommandValidator : AbstractValidator<AddToCartCommand>
{
    public AddToCartCommandValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0).WithMessage("Produit invalide.").OverridePropertyName("productId");
        RuleFor(x => x.Quantity)
            .InclusiveBetween(1, CartItem.MaxQuantity).WithMessage($"La quantité doit être comprise entre 1 et {CartItem.MaxQuantity}.")
            .OverridePropertyName("quantity");
    }
}

public sealed class AddToCartCommandHandler : IRequestHandler<AddToCartCommand, CartDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly CurrentCustomer _currentCustomer;

    public AddToCartCommandHandler(IApplicationDbContext context, IFileStorage storage, CurrentCustomer currentCustomer)
    {
        _context = context;
        _storage = storage;
        _currentCustomer = currentCustomer;
    }

    public async Task<CartDto> Handle(AddToCartCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);
        var available = await CartRules.AvailableAsync(_context, request.ProductId, request.VariantId, cancellationToken);

        var cart = await CartRules.GetOrCreateAsync(_context, customer, cancellationToken);
        var line = cart.Find(request.ProductId, request.VariantId);
        var quantity = (line?.Quantity ?? 0) + request.Quantity;

        CartRules.EnsureStock(quantity, available);

        if (line is null)
        {
            cart.AddLine(request.ProductId, request.VariantId, quantity);
        }
        else
        {
            line.SetQuantity(quantity);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return await CartRules.ViewAsync(_context, _storage, customer.Id, cancellationToken);
    }
}

// ─── Change quantity / remove ────────────────────────────────────────────────────────────────────────

public sealed record UpdateCartItemCommand(int Id, int Quantity) : IRequest<CartDto>;

public sealed class UpdateCartItemCommandValidator : AbstractValidator<UpdateCartItemCommand>
{
    public UpdateCartItemCommandValidator()
    {
        RuleFor(x => x.Quantity)
            .InclusiveBetween(1, CartItem.MaxQuantity).WithMessage($"La quantité doit être comprise entre 1 et {CartItem.MaxQuantity}.")
            .OverridePropertyName("quantity");
    }
}

public sealed class UpdateCartItemCommandHandler : IRequestHandler<UpdateCartItemCommand, CartDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly CurrentCustomer _currentCustomer;

    public UpdateCartItemCommandHandler(IApplicationDbContext context, IFileStorage storage, CurrentCustomer currentCustomer)
    {
        _context = context;
        _storage = storage;
        _currentCustomer = currentCustomer;
    }

    public async Task<CartDto> Handle(UpdateCartItemCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        // Only a line of THIS customer's cart: another customer's line answers 404.
        var line = await _context.CartItems
                       .FirstOrDefaultAsync(i => i.Id == request.Id && i.Cart.CustomerId == customer.Id, cancellationToken)
                   ?? throw CartRules.LineNotFound();

        var available = await CartRules.AvailableAsync(_context, line.ProductId, line.VariantId, cancellationToken);
        CartRules.EnsureStock(request.Quantity, available);

        line.SetQuantity(request.Quantity);
        await _context.SaveChangesAsync(cancellationToken);

        return await CartRules.ViewAsync(_context, _storage, customer.Id, cancellationToken);
    }
}

public sealed record RemoveCartItemCommand(int Id) : IRequest<CartDto>;

public sealed class RemoveCartItemCommandHandler : IRequestHandler<RemoveCartItemCommand, CartDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly CurrentCustomer _currentCustomer;

    public RemoveCartItemCommandHandler(IApplicationDbContext context, IFileStorage storage, CurrentCustomer currentCustomer)
    {
        _context = context;
        _storage = storage;
        _currentCustomer = currentCustomer;
    }

    public async Task<CartDto> Handle(RemoveCartItemCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        var line = await _context.CartItems
                       .FirstOrDefaultAsync(i => i.Id == request.Id && i.Cart.CustomerId == customer.Id, cancellationToken)
                   ?? throw CartRules.LineNotFound();

        _context.CartItems.Remove(line);
        await _context.SaveChangesAsync(cancellationToken);

        return await CartRules.ViewAsync(_context, _storage, customer.Id, cancellationToken);
    }
}

// ─── Browser cart → server cart (D26) ────────────────────────────────────────────────────────────────

public sealed record MergeCartLine(int ProductId, int? VariantId, int Quantity);

/// <summary>
/// Called right after login with the cart kept in the browser (product, variant, quantity — never prices).
/// Each line is added to the server cart when possible; the quantity is reduced to the stock available, and lines
/// that can no longer be ordered are skipped. Each change is explained in a notice.
/// </summary>
public sealed record MergeCartCommand(IReadOnlyList<MergeCartLine> Items) : IRequest<CartMergeResultDto>;

public sealed class MergeCartCommandValidator : AbstractValidator<MergeCartCommand>
{
    public MergeCartCommandValidator()
    {
        RuleFor(x => x.Items)
            .NotNull().WithMessage("Le panier est vide.")
            .Must(items => items is null || items.Count <= Cart.MaxLines)
            .WithMessage($"Un panier contient au plus {Cart.MaxLines} articles différents.")
            .OverridePropertyName("items");
        RuleForEach(x => x.Items).ChildRules(line =>
        {
            line.RuleFor(l => l.Quantity).InclusiveBetween(1, CartItem.MaxQuantity)
                .WithMessage($"La quantité doit être comprise entre 1 et {CartItem.MaxQuantity}.");
        }).OverridePropertyName("items");
    }
}

public sealed class MergeCartCommandHandler : IRequestHandler<MergeCartCommand, CartMergeResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly CurrentCustomer _currentCustomer;

    public MergeCartCommandHandler(IApplicationDbContext context, IFileStorage storage, CurrentCustomer currentCustomer)
    {
        _context = context;
        _storage = storage;
        _currentCustomer = currentCustomer;
    }

    public async Task<CartMergeResultDto> Handle(MergeCartCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);
        var cart = await CartRules.GetOrCreateAsync(_context, customer, cancellationToken);
        var notices = new List<string>();

        // Names for the notices (this shop's products only, through the tenant filter).
        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var names = await _context.Products.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        // The same product / variant twice in the browser cart counts once.
        var wanted = request.Items
            .GroupBy(i => (i.ProductId, i.VariantId))
            .Select(g => (g.Key.ProductId, g.Key.VariantId, Quantity: g.Sum(i => i.Quantity)));

        foreach (var (productId, variantId, quantity) in wanted)
        {
            var name = names.TryGetValue(productId, out var n) ? $"« {n} »" : "Un article";

            int available;
            try
            {
                available = await CartRules.AvailableAsync(_context, productId, variantId, cancellationToken);
            }
            catch (Exception ex) when (ex is ResourceNotFoundException or ValidationException or DomainException)
            {
                notices.Add($"{name} n'est plus disponible et n'a pas été ajouté à votre panier.");
                continue;
            }

            var line = cart.Find(productId, variantId);
            var current = line?.Quantity ?? 0;
            var target = Math.Min(Math.Min(current + quantity, available), CartItem.MaxQuantity);

            if (available <= 0)
            {
                notices.Add($"{name} est en rupture de stock et n'a pas été ajouté à votre panier.");
                continue;
            }

            if (target < current + quantity)
            {
                notices.Add($"{name} : quantité ramenée à {target} (stock disponible).");
            }

            if (target <= current)
            {
                continue;
            }

            if (line is not null)
            {
                line.SetQuantity(target);
            }
            else if (cart.Items.Count < Cart.MaxLines)
            {
                cart.AddLine(productId, variantId, target);
            }
            else
            {
                notices.Add($"{name} n'a pas été ajouté : votre panier contient déjà {Cart.MaxLines} articles différents.");
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return new CartMergeResultDto(await CartRules.ViewAsync(_context, _storage, customer.Id, cancellationToken), notices);
    }
}
