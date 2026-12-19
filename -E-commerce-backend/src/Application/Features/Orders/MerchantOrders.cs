using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Orders;

// Merchant side of the orders (US-020..022): the CURRENT shop's orders only (tenant filter), read from the order's own
// copies — names, options, prices, address and delivery are never recomputed from today's catalogue.

public sealed record MerchantOrderListItemDto(
    int Number,
    string Reference,
    DateTimeOffset PlacedAt,
    string CustomerName,
    string ShippingCity,
    string ShippingGovernorate,
    int ItemCount,
    decimal Total,
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    OrderStatus Status);

public sealed record OrderStatusCountDto(OrderStatus Status, int Count);

public sealed record MerchantOrderCustomerDto(int Id, string FullName, string? Email, string? Phone, bool IsBlocked);

public sealed record MerchantOrderItemDto(
    int? ProductId, int? VariantId, string ProductName, string? VariantLabel, string Sku, decimal UnitPrice, int Quantity,
    decimal LineTotal, string? ImageUrl);

/// <param name="ChangedBy">"Client" for the order placed by the customer, otherwise the staff member's name.</param>
public sealed record MerchantOrderHistoryDto(
    OrderStatus? FromStatus, OrderStatus ToStatus, DateTimeOffset ChangedAt, string ChangedBy, string? Note);

/// <param name="NextStatuses">Where the order can go from its current status (D29); empty when final.</param>
/// <param name="StockDeductedAt">When its units left the stock (confirmation); null = not taken.</param>
public sealed record MerchantOrderDto(
    int Number,
    string Reference,
    DateTimeOffset PlacedAt,
    OrderStatus Status,
    IReadOnlyList<OrderStatus> NextStatuses,
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    DateTimeOffset? PaidAt,
    MerchantOrderCustomerDto Customer,
    IReadOnlyList<MerchantOrderItemDto> Items,
    decimal Subtotal,
    decimal Discount,
    string? CouponCode,
    decimal DeliveryFee,
    decimal Total,
    string DeliveryMethodName,
    string? DeliveryEstimatedDelay,
    OrderAddressDto ShippingAddress,
    string? CustomerNote,
    DateTimeOffset? StockDeductedAt,
    DateTimeOffset? StockRestoredAt,
    IReadOnlyList<MerchantOrderHistoryDto> History,
    int CommentCount);

/// <summary>
/// The shop's orders, most recent first. <paramref name="Search"/>: order number ("1001" or "#1001"), or the customer's
/// name, email or phone. <paramref name="From"/> / <paramref name="To"/>: order dates, both days included (shop time).
/// </summary>
public sealed record GetOrdersQuery(
    int? Page = null,
    int? PageSize = null,
    string? Search = null,
    OrderStatus? Status = null,
    DateOnly? From = null,
    DateOnly? To = null) : IRequest<PagedResult<MerchantOrderListItemDto>>;

public sealed class GetOrdersQueryValidator : AbstractValidator<GetOrdersQuery>
{
    public GetOrdersQueryValidator()
    {
        RuleFor(q => q.Search)
            .MaximumLength(100).WithMessage("La recherche est trop longue (100 caractères maximum).")
            .OverridePropertyName("search");
        RuleFor(q => q.Status).IsInEnum().OverridePropertyName("status");
        RuleFor(q => q.To)
            .Must((q, to) => to is null || q.From is null || to >= q.From)
            .WithMessage("La date de fin doit être après la date de début.")
            .OverridePropertyName("to");
    }
}

public sealed class GetOrdersQueryHandler : IRequestHandler<GetOrdersQuery, PagedResult<MerchantOrderListItemDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;

    public GetOrdersQueryHandler(IApplicationDbContext context, ITenantContext tenant)
    {
        _context = context;
        _tenant = tenant;
    }

    public async Task<PagedResult<MerchantOrderListItemDto>> Handle(GetOrdersQuery request, CancellationToken cancellationToken)
    {
        // Tenant filter: only the current shop's orders.
        var query = _context.Orders.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().TrimStart('#').ToLower();
            query = int.TryParse(term, out var number)
                ? query.Where(o => o.Number == number
                                   || (o.CustomerPhone != null && o.CustomerPhone.Contains(term))
                                   || o.ShippingPhone.Contains(term))
                : query.Where(o => o.CustomerName.ToLower().Contains(term)
                                   || (o.CustomerEmail != null && o.CustomerEmail.ToLower().Contains(term))
                                   || o.ShippingFullName.ToLower().Contains(term));
        }

        if (request.Status is { } status)
        {
            query = query.Where(o => o.Status == status);
        }

        if (request.From is not null || request.To is not null)
        {
            var zone = await OrderDates.ShopTimeZoneAsync(_context, _tenant.RequiredStoreId, cancellationToken);
            if (request.From is { } from)
            {
                var start = OrderDates.StartOfDay(from, zone);
                query = query.Where(o => o.PlacedAt >= start);
            }

            if (request.To is { } to)
            {
                var end = OrderDates.StartOfDay(to.AddDays(1), zone);
                query = query.Where(o => o.PlacedAt < end);
            }
        }

        var page = await query
            .OrderByDescending(o => o.PlacedAt).ThenByDescending(o => o.Number)
            .Select(o => new
            {
                o.Number,
                o.PlacedAt,
                o.CustomerName,
                o.ShippingCity,
                o.ShippingGovernorate,
                ItemCount = o.Items.Sum(i => i.Quantity),
                o.Total,
                o.PaymentMethod,
                PaymentStatus = o.Payment != null ? o.Payment.Status : PaymentStatus.Pending,
                o.Status,
            })
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return new PagedResult<MerchantOrderListItemDto>(
            [
                .. page.Items.Select(o => new MerchantOrderListItemDto(
                    o.Number, $"#{o.Number}", o.PlacedAt, o.CustomerName, o.ShippingCity, o.ShippingGovernorate, o.ItemCount,
                    o.Total, o.PaymentMethod, o.PaymentStatus, o.Status)),
            ],
            page.Page, page.PageSize, page.Total);
    }
}

/// <summary>Number of orders per status (tabs of the order list). Every status is listed, 0 included.</summary>
public sealed record GetOrderStatusCountsQuery : IRequest<IReadOnlyList<OrderStatusCountDto>>;

public sealed class GetOrderStatusCountsQueryHandler : IRequestHandler<GetOrderStatusCountsQuery, IReadOnlyList<OrderStatusCountDto>>
{
    private readonly IApplicationDbContext _context;

    public GetOrderStatusCountsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<OrderStatusCountDto>> Handle(GetOrderStatusCountsQuery request, CancellationToken cancellationToken)
    {
        var counts = await _context.Orders.AsNoTracking()
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);

        return [.. Enum.GetValues<OrderStatus>().Select(s => new OrderStatusCountDto(s, counts.GetValueOrDefault(s)))];
    }
}

/// <summary>One order of the shop, by its number.</summary>
public sealed record GetMerchantOrderQuery(int Number) : IRequest<MerchantOrderDto>;

public sealed class GetMerchantOrderQueryHandler : IRequestHandler<GetMerchantOrderQuery, MerchantOrderDto>
{
    private readonly MerchantOrderReader _reader;

    public GetMerchantOrderQueryHandler(MerchantOrderReader reader)
    {
        _reader = reader;
    }

    public Task<MerchantOrderDto> Handle(GetMerchantOrderQuery request, CancellationToken cancellationToken) =>
        _reader.ReadAsync(request.Number, cancellationToken);
}

/// <summary>Builds the merchant's view of one order (shared by the detail and the status change).</summary>
public sealed class MerchantOrderReader
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly IUserAccounts _accounts;

    public MerchantOrderReader(IApplicationDbContext context, IFileStorage storage, IUserAccounts accounts)
    {
        _context = context;
        _storage = storage;
        _accounts = accounts;
    }

    public static ResourceNotFoundException NotFound() => new("Commande introuvable.");

    public async Task<MerchantOrderDto> ReadAsync(int number, CancellationToken cancellationToken)
    {
        var order = await _context.Orders.AsNoTracking()
                        .Include(o => o.Items)
                        .Include(o => o.StatusHistory)
                        .Include(o => o.Payment)
                        .Include(o => o.Customer)
                        .FirstOrDefaultAsync(o => o.Number == number, cancellationToken)
                    ?? throw NotFound();

        var commentCount = await _context.OrderComments.CountAsync(c => c.OrderId == order.Id, cancellationToken);

        // Today's photo of each product that still exists (the order itself keeps names and prices).
        var productIds = order.Items.Where(i => i.ProductId != null).Select(i => i.ProductId!.Value).Distinct().ToList();
        var thumbnails = await _context.ProductImages.AsNoTracking()
            .Where(m => m.IsPrimary && productIds.Contains(m.ProductId))
            .ToDictionaryAsync(m => m.ProductId, m => m.ThumbnailKey, cancellationToken);

        var staffIds = order.StatusHistory
            .Select(h => h.ChangedByUserId)
            .Where(id => id != null && id != order.Customer.UserId)
            .Select(id => id!)
            .Distinct()
            .ToList();
        var staff = await _accounts.GetSummariesAsync(staffIds, cancellationToken);

        string Author(string? userId) =>
            userId is null ? "Système"
            : userId == order.Customer.UserId ? "Client"
            : staff.GetValueOrDefault(userId)?.FullName ?? "Équipe";

        return new MerchantOrderDto(
            order.Number,
            order.Reference,
            order.PlacedAt,
            order.Status,
            OrderWorkflow.NextStatuses(order.Status),
            order.PaymentMethod,
            order.Payment?.Status ?? PaymentStatus.Pending,
            order.Payment?.PaidAt,
            new MerchantOrderCustomerDto(
                order.CustomerId, order.CustomerName, order.CustomerEmail, order.CustomerPhone, order.Customer.IsBlocked),
            [
                .. order.Items.OrderBy(i => i.Id).Select(i => new MerchantOrderItemDto(
                    i.ProductId, i.VariantId, i.ProductName, i.VariantLabel, i.Sku, i.UnitPrice, i.Quantity, i.LineTotal,
                    i.ProductId is { } id && thumbnails.TryGetValue(id, out var key) ? _storage.GetPublicUrl(key) : null)),
            ],
            order.Subtotal,
            order.Discount,
            order.CouponCode,
            order.DeliveryFee,
            order.Total,
            order.DeliveryMethodName,
            order.DeliveryEstimatedDelay,
            new OrderAddressDto(
                order.ShippingFullName, order.ShippingPhone, order.ShippingStreet, order.ShippingCity,
                order.ShippingGovernorate, order.ShippingPostalCode),
            order.CustomerNote,
            order.StockDeductedAt,
            order.StockRestoredAt,
            [
                .. order.StatusHistory.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).Select(h => new MerchantOrderHistoryDto(
                    h.FromStatus, h.ToStatus, h.ChangedAt, Author(h.ChangedByUserId), h.Note)),
            ],
            commentCount);
    }
}

/// <summary>Order dates are filtered by days of the SHOP's time zone (Africa/Tunis by default).</summary>
internal static class OrderDates
{
    public static async Task<TimeZoneInfo> ShopTimeZoneAsync(IApplicationDbContext context, int storeId, CancellationToken cancellationToken)
    {
        var id = await context.Stores.Where(s => s.Id == storeId).Select(s => s.TimeZone).FirstOrDefaultAsync(cancellationToken);
        return id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
            ? zone
            : TimeZoneInfo.CreateCustomTimeZone("Tunisia", TimeSpan.FromHours(1), "Tunisie", "Tunisie");
    }

    public static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
