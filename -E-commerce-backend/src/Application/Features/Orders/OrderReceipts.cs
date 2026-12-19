using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Orders;

// The order's "Bon de commande" (D31): a printable summary of the order as it was placed, for the shop and for the
// customer. It is NOT a legal invoice: no invoice number, no legal mentions, no VAT (the invoice rules are still open).
// Merchant: orders.invoice, current shop only. Customer: their own orders only.

/// <summary>Everything the PDF shows, already in French and in the shop's time zone.</summary>
public sealed record OrderReceipt(
    string ShopName,
    string? ShopAddress,
    string? ShopPhone,
    string? ShopEmail,
    string Reference,
    DateTimeOffset PlacedAt,
    string StatusLabel,
    string CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    string ShippingFullName,
    string ShippingPhone,
    string ShippingStreet,
    string ShippingCity,
    string ShippingGovernorate,
    string? ShippingPostalCode,
    string DeliveryMethodName,
    string? DeliveryEstimatedDelay,
    IReadOnlyList<OrderReceiptLine> Lines,
    decimal Subtotal,
    decimal Discount,
    string? CouponCode,
    decimal DeliveryFee,
    decimal Total,
    string PaymentMethodLabel,
    string PaymentStatusLabel,
    string? CustomerNote,
    DateTimeOffset PrintedAt)
{
    public const string NotAnInvoiceNotice =
        "Ce document est un récapitulatif de commande. Il ne constitue pas une facture.";
}

public sealed record OrderReceiptLine(string ProductName, string? VariantLabel, string Sku, int Quantity, decimal UnitPrice, decimal LineTotal);

public sealed record OrderReceiptFile(string FileName, byte[] Content)
{
    public const string ContentType = "application/pdf";
}

/// <summary>Builds the receipt data of one order found in <c>orders</c> (already restricted by the caller).</summary>
public sealed class OrderReceiptBuilder
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public OrderReceiptBuilder(IApplicationDbContext context, ITenantContext tenant, TimeProvider time)
    {
        _context = context;
        _tenant = tenant;
        _time = time;
    }

    public static string FileName(int number) => $"bon-de-commande-{number}.pdf";

    public static string PaymentMethodLabel(PaymentMethod method) => method switch
    {
        PaymentMethod.CashOnDelivery => "Paiement à la livraison",
        _ => method.ToString(),
    };

    public static string PaymentStatusLabel(PaymentStatus status) => status switch
    {
        PaymentStatus.Pending => "À payer à la livraison",
        PaymentStatus.Paid => "Payée",
        PaymentStatus.Refunded => "Remboursée",
        PaymentStatus.Failed => "Non payée",
        _ => status.ToString(),
    };

    /// <summary>Null when the order is not found in <paramref name="orders"/>.</summary>
    public async Task<OrderReceipt?> BuildAsync(IQueryable<Order> orders, int number, CancellationToken cancellationToken)
    {
        // Tenant filter on Orders: only the current shop's orders, whatever the caller passed.
        var order = await orders.AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.Payment)
            .FirstOrDefaultAsync(o => o.Number == number, cancellationToken);

        if (order is null)
        {
            return null;
        }

        var storeId = _tenant.RequiredStoreId;
        var shop = await _context.Stores.AsNoTracking()
            .Where(s => s.Id == storeId)
            .Select(s => new { s.Name, s.Address, s.Phone, s.Email })
            .SingleAsync(cancellationToken);
        var zone = await OrderDates.ShopTimeZoneAsync(_context, storeId, cancellationToken);

        return new OrderReceipt(
            shop.Name, shop.Address, shop.Phone, shop.Email,
            order.Reference,
            TimeZoneInfo.ConvertTime(order.PlacedAt, zone),
            OrderWorkflow.Label(order.Status),
            order.CustomerName, order.CustomerEmail, order.CustomerPhone,
            order.ShippingFullName, order.ShippingPhone, order.ShippingStreet, order.ShippingCity, order.ShippingGovernorate,
            order.ShippingPostalCode,
            order.DeliveryMethodName, order.DeliveryEstimatedDelay,
            [
                .. order.Items.OrderBy(i => i.Id).Select(i => new OrderReceiptLine(
                    i.ProductName, i.VariantLabel, i.Sku, i.Quantity, i.UnitPrice, i.LineTotal)),
            ],
            order.Subtotal, order.Discount, order.CouponCode, order.DeliveryFee, order.Total,
            PaymentMethodLabel(order.PaymentMethod),
            PaymentStatusLabel(order.Payment?.Status ?? PaymentStatus.Pending),
            order.CustomerNote,
            TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone));
    }
}

/// <summary>Merchant side: the receipt of an order of the current shop (orders.invoice).</summary>
public sealed record GetOrderReceiptQuery(int Number) : IRequest<OrderReceiptFile>;

public sealed class GetOrderReceiptQueryHandler : IRequestHandler<GetOrderReceiptQuery, OrderReceiptFile>
{
    private readonly IApplicationDbContext _context;
    private readonly OrderReceiptBuilder _builder;
    private readonly IOrderReceiptRenderer _renderer;

    public GetOrderReceiptQueryHandler(IApplicationDbContext context, OrderReceiptBuilder builder, IOrderReceiptRenderer renderer)
    {
        _context = context;
        _builder = builder;
        _renderer = renderer;
    }

    public async Task<OrderReceiptFile> Handle(GetOrderReceiptQuery request, CancellationToken cancellationToken)
    {
        var receipt = await _builder.BuildAsync(_context.Orders, request.Number, cancellationToken)
                      ?? throw MerchantOrderReader.NotFound();

        return new OrderReceiptFile(OrderReceiptBuilder.FileName(request.Number), _renderer.Render(receipt));
    }
}

/// <summary>Customer side (Espace Client): the receipt of one of MY orders.</summary>
public sealed record GetMyOrderReceiptQuery(int Number) : IRequest<OrderReceiptFile>;

public sealed class GetMyOrderReceiptQueryHandler : IRequestHandler<GetMyOrderReceiptQuery, OrderReceiptFile>
{
    private readonly IApplicationDbContext _context;
    private readonly CurrentCustomer _currentCustomer;
    private readonly OrderReceiptBuilder _builder;
    private readonly IOrderReceiptRenderer _renderer;

    public GetMyOrderReceiptQueryHandler(
        IApplicationDbContext context, CurrentCustomer currentCustomer, OrderReceiptBuilder builder, IOrderReceiptRenderer renderer)
    {
        _context = context;
        _currentCustomer = currentCustomer;
        _builder = builder;
        _renderer = renderer;
    }

    public async Task<OrderReceiptFile> Handle(GetMyOrderReceiptQuery request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        // Another customer's order answers "not found", like the order page itself.
        var receipt = await _builder.BuildAsync(_context.Orders.Where(o => o.CustomerId == customer.Id), request.Number, cancellationToken)
                      ?? throw new ResourceNotFoundException("Commande introuvable.");

        return new OrderReceiptFile(OrderReceiptBuilder.FileName(request.Number), _renderer.Render(receipt));
    }
}
