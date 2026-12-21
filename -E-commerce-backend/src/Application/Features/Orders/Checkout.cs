using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Coupons;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Application.Features.Notifications;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Orders;

/// <summary>
/// Checkout (US-043..045): turns the customer's cart into a cash-on-delivery order (D8), status Pending.
/// The shop is the one of the address; the customer, the cart, the delivery address and the delivery method are
/// all checked on the server (the method must deliver to the address's governorate). Prices, stock and the delivery fee
/// (free from the method's threshold) are read from the database, never from the browser.
/// </summary>
/// <param name="IdempotencyKey">Random key created by the browser for this checkout: sending it again returns the same order.</param>
/// <param name="AddressId">One of the customer's saved addresses.</param>
/// <param name="CouponCode">Optional promo code (D34): checked and counted again here, never trusted from the page.</param>
public sealed record PlaceOrderCommand(
    Guid IdempotencyKey, int AddressId, int DeliveryMethodId, string? Note, string? CouponCode = null)
    : IRequest<OrderPlacedDto>;

public sealed record OrderPlacedDto(
    int Number, string Reference, OrderStatus Status, PaymentMethod PaymentMethod, decimal Total, DateTimeOffset PlacedAt)
{
    internal static OrderPlacedDto From(Order o) => new(o.Number, o.Reference, o.Status, o.PaymentMethod, o.Total, o.PlacedAt);
}

public sealed class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().WithMessage("Clé de commande manquante. Rechargez la page.")
            .OverridePropertyName("idempotencyKey");
        RuleFor(x => x.AddressId).GreaterThan(0).WithMessage("Choisissez une adresse de livraison.")
            .OverridePropertyName("addressId");
        RuleFor(x => x.DeliveryMethodId).GreaterThan(0).WithMessage("Choisissez un mode de livraison.")
            .OverridePropertyName("deliveryMethodId");
        RuleFor(x => x.CouponCode).MaximumLength(50).WithMessage("Ce code promo n'existe pas.")
            .OverridePropertyName("couponCode");
        RuleFor(x => x.Note).MaximumLength(Order.NoteMaxLength)
            .WithMessage($"Le message est trop long ({Order.NoteMaxLength} caractères maximum).")
            .OverridePropertyName("note");
    }
}

public sealed class PlaceOrderCommandHandler : IRequestHandler<PlaceOrderCommand, OrderPlacedDto>
{
    public const string CartChangedMessage =
        "Votre panier a changé : certains articles ne sont plus disponibles dans la quantité demandée. Vérifiez votre panier.";

    private readonly IApplicationDbContext _context;
    private readonly CurrentCustomer _currentCustomer;
    private readonly TimeProvider _timeProvider;
    private readonly OrderNotifier _notifier;
    private readonly ITenantContext _tenant;
    private readonly AuditTrail _audit;

    public PlaceOrderCommandHandler(
        IApplicationDbContext context, CurrentCustomer currentCustomer, TimeProvider timeProvider, OrderNotifier notifier,
        ITenantContext tenant, AuditTrail audit)
    {
        _tenant = tenant;
        _audit = audit;
        _context = context;
        _currentCustomer = currentCustomer;
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    private Task<Order?> AlreadyPlacedAsync(int customerId, Guid key, CancellationToken cancellationToken) =>
        _context.Orders.FirstOrDefaultAsync(o => o.CustomerId == customerId && o.IdempotencyKey == key, cancellationToken);

    public async Task<OrderPlacedDto> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        // The same checkout sent again (double click, network retry): the order already exists.
        if (await AlreadyPlacedAsync(customer.Id, request.IdempotencyKey, cancellationToken) is { } existing)
        {
            return OrderPlacedDto.From(existing);
        }

        // Only an address of THIS customer, and an ACTIVE delivery method of THIS shop (tenant filter).
        var address = await _context.CustomerAddresses.AsNoTracking()
                          .FirstOrDefaultAsync(a => a.Id == request.AddressId && a.CustomerId == customer.Id, cancellationToken)
                      ?? throw FieldErrors.For("addressId", "Choisissez une de vos adresses de livraison.");

        var deliveryMethod = await _context.DeliveryMethods.AsNoTracking()
                                 .FirstOrDefaultAsync(d => d.Id == request.DeliveryMethodId && d.IsActive, cancellationToken)
                             ?? throw FieldErrors.For("deliveryMethodId", "Ce mode de livraison n'est pas disponible.");

        if (!deliveryMethod.Serves(address.Governorate))
        {
            throw FieldErrors.For("deliveryMethodId", $"Ce mode de livraison ne livre pas dans le gouvernorat de {address.Governorate}.");
        }

        var order = await _context.ExecuteInTransactionAsync(async () =>
        {
            // One checkout at a time in this shop: the stock check and the order number stay correct.
            await _context.AcquireCheckoutLockAsync(cancellationToken);

            if (await AlreadyPlacedAsync(customer.Id, request.IdempotencyKey, cancellationToken) is { } placed)
            {
                return placed;
            }

            var lines = await _context.CartItems
                .Include(i => i.Product)
                .Include(i => i.Variant)
                .Where(i => i.Cart.CustomerId == customer.Id)
                .OrderBy(i => i.Id)
                .ToListAsync(cancellationToken);

            if (lines.Count == 0)
            {
                throw new DomainException("Votre panier est vide.");
            }

            var productIds = lines.Select(l => l.ProductId).Distinct().ToList();
            var productsWithOptions = await _context.ProductVariants
                .Where(v => productIds.Contains(v.ProductId))
                .Select(v => v.ProductId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var pending = await PendingQuantities.LoadAsync(_context, productIds, cancellationToken);

            var items = new List<OrderItem>();
            foreach (var line in lines)
            {
                var product = line.Product;
                var variant = line.Variant;

                var stock = variant?.StockQuantity ?? product.StockQuantity;
                var available = PendingQuantities.Available(stock, pending.Of(product.Id, variant?.Id));

                var orderable = product.Status == ProductStatus.Active
                                && (variant is not null || !productsWithOptions.Contains(product.Id))
                                && line.Quantity <= available;
                if (!orderable)
                {
                    throw new DomainException(CartChangedMessage);
                }

                items.Add(OrderItem.Create(
                    product.Id,
                    variant?.Id,
                    product.Name,
                    variant?.Label,
                    variant?.Sku ?? product.Sku,
                    variant?.Price ?? product.PromoPrice ?? product.Price,
                    line.Quantity));
            }

            // The promo code (D34), checked again under the shop's checkout lock: its last use cannot be taken twice.
            Coupon? coupon = null;
            var now = _timeProvider.GetUtcNow();
            if (!string.IsNullOrWhiteSpace(request.CouponCode))
            {
                var today = await CouponRules.ShopTodayAsync(_context, _tenant.RequiredStoreId, _timeProvider, cancellationToken);
                coupon = await CouponRules.UsableAsync(_context, request.CouponCode, today, cancellationToken);
                coupon.RecordUse(today);
            }

            var lastNumber = await _context.Orders.MaxAsync(o => (int?)o.Number, cancellationToken);
            var number = Math.Max(Order.FirstNumber, (lastNumber ?? 0) + 1);

            // StoreId is set from the current shop by the persistence layer.
            var newOrder = Order.Place(
                customer, address, deliveryMethod, request.IdempotencyKey, number, request.Note, items, now, coupon);
            _context.Orders.Add(newOrder);

            // The staff's in-app notices and the shop's email (D32), saved with the order: both or neither.
            await _notifier.AddForNewOrderAsync(newOrder, now, cancellationToken);

            // US-067: the order's creation is traced with its author (the customer), saved with the order itself.
            // Its lifecycle is in OrderStatusHistory (initial Pending row); this line is the system-level trace.
            _audit.Add(new AuditEntry(
                AuditActions.OrderCreated, customer.UserId, customer.Email ?? customer.Phone, IpAddress: null, _tenant.RequiredStoreId,
                nameof(Order), number.ToString(CultureInfo.InvariantCulture),
                AuditTrail.Details(new
                {
                    reference = newOrder.Reference,
                    total = newOrder.Total,
                    lines = newOrder.Items.Count,
                    status = newOrder.Status.ToString(),
                    coupon = newOrder.CouponCode,
                })));

            // The cart is emptied in the same transaction: no order without its cart cleared, and the reverse.
            _context.CartItems.RemoveRange(lines);

            await _context.SaveChangesAsync(cancellationToken);
            return newOrder;
        }, cancellationToken);

        return OrderPlacedDto.From(order);
    }
}
