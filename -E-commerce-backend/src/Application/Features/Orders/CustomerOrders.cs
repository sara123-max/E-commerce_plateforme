using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Orders;

// Espace Client — the signed-in customer's own orders (US-046), in the shop of the address. Every query goes
// through the tenant filter AND is limited to the current customer: another customer's order answers 404.

public sealed record CustomerOrderSummaryDto(
    int Number, string Reference, DateTimeOffset PlacedAt, OrderStatus Status, decimal Total, int ItemCount);

public sealed record CustomerOrderItemDto(
    int? ProductId, string ProductName, string? VariantLabel, decimal UnitPrice, int Quantity, decimal LineTotal, string? ImageUrl);

public sealed record OrderAddressDto(
    string FullName, string Phone, string Street, string City, string Governorate, string? PostalCode);

public sealed record OrderStatusStepDto(OrderStatus Status, DateTimeOffset ChangedAt);

public sealed record CustomerOrderDto(
    int Number,
    string Reference,
    DateTimeOffset PlacedAt,
    OrderStatus Status,
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    IReadOnlyList<CustomerOrderItemDto> Items,
    decimal Subtotal,
    decimal Discount,
    decimal DeliveryFee,
    decimal Total,
    string DeliveryMethodName,
    string? DeliveryEstimatedDelay,
    OrderAddressDto ShippingAddress,
    string? Note,
    IReadOnlyList<OrderStatusStepDto> History);

/// <summary>The customer's orders, most recent first.</summary>
public sealed record GetMyOrdersQuery(int? Page = null, int? PageSize = null) : IRequest<PagedResult<CustomerOrderSummaryDto>>;

public sealed class GetMyOrdersQueryHandler : IRequestHandler<GetMyOrdersQuery, PagedResult<CustomerOrderSummaryDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly CurrentCustomer _currentCustomer;

    public GetMyOrdersQueryHandler(IApplicationDbContext context, CurrentCustomer currentCustomer)
    {
        _context = context;
        _currentCustomer = currentCustomer;
    }

    public async Task<PagedResult<CustomerOrderSummaryDto>> Handle(GetMyOrdersQuery request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        var page = await _context.Orders.AsNoTracking()
            .Where(o => o.CustomerId == customer.Id)
            .OrderByDescending(o => o.PlacedAt).ThenByDescending(o => o.Number)
            .Select(o => new { o.Number, o.PlacedAt, o.Status, o.Total, ItemCount = o.Items.Sum(i => i.Quantity) })
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return new PagedResult<CustomerOrderSummaryDto>(
            [.. page.Items.Select(o => new CustomerOrderSummaryDto(o.Number, $"#{o.Number}", o.PlacedAt, o.Status, o.Total, o.ItemCount))],
            page.Page, page.PageSize, page.Total);
    }
}

/// <summary>One of the customer's orders, by its number in the shop.</summary>
public sealed record GetMyOrderQuery(int Number) : IRequest<CustomerOrderDto>;

public sealed class GetMyOrderQueryHandler : IRequestHandler<GetMyOrderQuery, CustomerOrderDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly CurrentCustomer _currentCustomer;

    public GetMyOrderQueryHandler(IApplicationDbContext context, IFileStorage storage, CurrentCustomer currentCustomer)
    {
        _context = context;
        _storage = storage;
        _currentCustomer = currentCustomer;
    }

    public async Task<CustomerOrderDto> Handle(GetMyOrderQuery request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        var order = await _context.Orders.AsNoTracking()
                        .Include(o => o.Items)
                        .Include(o => o.StatusHistory)
                        .Include(o => o.Payment)
                        .FirstOrDefaultAsync(o => o.Number == request.Number && o.CustomerId == customer.Id, cancellationToken)
                    ?? throw new ResourceNotFoundException("Commande introuvable.");

        // Today's photo of each product that still exists (the order itself keeps names and prices).
        var productIds = order.Items.Where(i => i.ProductId != null).Select(i => i.ProductId!.Value).Distinct().ToList();
        var thumbnails = await _context.ProductImages.AsNoTracking()
            .Where(m => m.IsPrimary && productIds.Contains(m.ProductId))
            .ToDictionaryAsync(m => m.ProductId, m => m.ThumbnailKey, cancellationToken);

        return new CustomerOrderDto(
            order.Number,
            order.Reference,
            order.PlacedAt,
            order.Status,
            order.PaymentMethod,
            order.Payment?.Status ?? PaymentStatus.Pending,
            [
                .. order.Items.OrderBy(i => i.Id).Select(i => new CustomerOrderItemDto(
                    i.ProductId, i.ProductName, i.VariantLabel, i.UnitPrice, i.Quantity, i.LineTotal,
                    i.ProductId is { } id && thumbnails.TryGetValue(id, out var key) ? _storage.GetPublicUrl(key) : null)),
            ],
            order.Subtotal,
            order.Discount,
            order.DeliveryFee,
            order.Total,
            order.DeliveryMethodName,
            order.DeliveryEstimatedDelay,
            new OrderAddressDto(
                order.ShippingFullName, order.ShippingPhone, order.ShippingStreet, order.ShippingCity,
                order.ShippingGovernorate, order.ShippingPostalCode),
            order.CustomerNote,
            [.. order.StatusHistory.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).Select(h => new OrderStatusStepDto(h.ToStatus, h.ChangedAt))]);
    }
}
