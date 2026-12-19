using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A customer's order in a shop (US-043..046). Cash on delivery only (D8). It keeps a COPY of everything the
/// customer saw when ordering — product names and prices, delivery address, delivery method and fee — so later
/// changes to the catalogue, the address book or the delivery settings never change an order.
/// Placed as Pending, then moved by the shop's staff through the allowed steps (<see cref="OrderWorkflow"/>, D29).
/// The stock is taken when the order is confirmed and given back once on cancellation or return (D22, D30).
/// </summary>
public class Order : BaseTenantEntity
{
    public const int NoteMaxLength = 500;
    /// <summary>The first order of a shop has this number; then +1 per order, per shop.</summary>
    public const int FirstNumber = 1001;

    // Required by EF Core.
    private Order()
    {
    }

    /// <summary>Order number, unique per shop (1001, 1002…).</summary>
    public int Number { get; private set; }

    /// <summary>What the customer and the merchant see: "#1001".</summary>
    public string Reference => $"#{Number}";

    public int CustomerId { get; private set; }
    public Customer Customer { get; private set; } = null!;

    /// <summary>Key sent by the browser with the checkout: the same key again returns this order (no double order).</summary>
    public Guid IdempotencyKey { get; private set; }

    public OrderStatus Status { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }

    // Customer at the time of the order
    public string CustomerName { get; private set; } = string.Empty;
    public string? CustomerEmail { get; private set; }
    public string? CustomerPhone { get; private set; }

    // Delivery address (copy)
    public string ShippingFullName { get; private set; } = string.Empty;
    public string ShippingPhone { get; private set; } = string.Empty;
    public string ShippingStreet { get; private set; } = string.Empty;
    public string ShippingCity { get; private set; } = string.Empty;
    public string ShippingGovernorate { get; private set; } = string.Empty;
    public string? ShippingPostalCode { get; private set; }

    // Delivery method (copy)
    public string DeliveryMethodName { get; private set; } = string.Empty;
    public string? DeliveryEstimatedDelay { get; private set; }

    // Amounts (TND, 3 decimals)
    public decimal Subtotal { get; private set; }
    /// <summary>Coupons come in Phase 5 (D24): always 0 for now.</summary>
    public decimal Discount { get; private set; }

    /// <summary>The promo code used (copied: the coupon can change or be deleted later). Null without coupon.</summary>
    public string? CouponCode { get; private set; }
    public decimal DeliveryFee { get; private set; }
    public decimal Total { get; private set; }

    /// <summary>Optional message of the customer for the shop.</summary>
    public string? CustomerNote { get; private set; }

    public DateTimeOffset PlacedAt { get; private set; }

    /// <summary>When the order's units were taken out of the stock (at confirmation). Null = never.</summary>
    public DateTimeOffset? StockDeductedAt { get; private set; }

    /// <summary>When those units were put back (cancellation or return). Null = not given back.</summary>
    public DateTimeOffset? StockRestoredAt { get; private set; }

    public ICollection<OrderItem> Items { get; private set; } = new List<OrderItem>();
    public ICollection<OrderStatusHistory> StatusHistory { get; private set; } = new List<OrderStatusHistory>();
    public Payment? Payment { get; private set; }
    public ICollection<OrderComment> Comments { get; private set; } = new List<OrderComment>();

    /// <summary>
    /// A new cash-on-delivery order, status Pending, with its first status line and its pending payment.
    /// The caller has checked the cart (products active, stock available), that the delivery method serves the
    /// address's governorate, and chosen the next number.
    /// </summary>
    public static Order Place(
        Customer customer,
        CustomerAddress address,
        DeliveryMethod deliveryMethod,
        Guid idempotencyKey,
        int number,
        string? note,
        IReadOnlyCollection<OrderItem> items,
        DateTimeOffset now,
        Coupon? coupon = null)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(deliveryMethod);

        if (items.Count == 0)
        {
            throw new DomainException("Votre panier est vide.");
        }

        if (number < FirstNumber)
        {
            throw new ArgumentOutOfRangeException(nameof(number));
        }

        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmedNote?.Length > NoteMaxLength)
        {
            throw new DomainException($"Le message est trop long ({NoteMaxLength} caractères maximum).");
        }

        var order = new Order
        {
            Number = number,
            Customer = customer,
            CustomerId = customer.Id,
            IdempotencyKey = idempotencyKey,
            Status = OrderStatus.Pending,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            CustomerName = customer.FullName,
            CustomerEmail = customer.Email,
            CustomerPhone = customer.Phone,
            ShippingFullName = address.FullName,
            ShippingPhone = address.Phone,
            ShippingStreet = address.Street,
            ShippingCity = address.City,
            ShippingGovernorate = address.Governorate,
            ShippingPostalCode = address.PostalCode,
            DeliveryMethodName = deliveryMethod.Name,
            DeliveryEstimatedDelay = deliveryMethod.EstimatedDelay,
            Discount = 0m,
            CouponCode = coupon?.Code,
            CustomerNote = trimmedNote,
            PlacedAt = now,
        };

        foreach (var item in items)
        {
            order.Items.Add(item);
        }

        order.Subtotal = items.Sum(i => i.LineTotal);
        // The coupon lowers the subtotal (D34); the free delivery threshold is compared AFTER the discount
        // (approved with Phase 4): a coupon cannot be what makes the delivery free.
        order.Discount = coupon?.DiscountFor(order.Subtotal) ?? 0m;
        order.DeliveryFee = deliveryMethod.FeeFor(order.Subtotal - order.Discount);
        order.Total = order.Subtotal - order.Discount + order.DeliveryFee;

        order.StatusHistory.Add(OrderStatusHistory.Initial(customer.UserId, now));
        order.Payment = Payment.CashOnDelivery(order.Total);

        return order;
    }

    /// <summary>
    /// Moves the order to <paramref name="to"/> if the life cycle allows it (D29), writes the history line and
    /// updates the payment (D30). Returns what must happen to the stock; the caller does it in the same transaction
    /// and then calls <see cref="MarkStockDeducted"/> / <see cref="MarkStockRestored"/>.
    /// </summary>
    /// <param name="restockOnReturn">For a return: put the units back in stock (the merchant's choice, D30).</param>
    public OrderStatusChange ChangeStatus(
        OrderStatus to, string userId, string? note, bool restockOnReturn, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new DomainException("L'auteur du changement est obligatoire.");
        }

        var from = Status;
        if (!OrderWorkflow.CanMove(from, to))
        {
            throw new DomainException(
                $"Impossible de passer la commande de « {OrderWorkflow.Label(from)} » à « {OrderWorkflow.Label(to)} ».");
        }

        var stock = OrderStockAction.None;
        if (to == OrderStatus.Confirmed && StockDeductedAt is null)
        {
            stock = OrderStockAction.Deduct;
        }
        else if ((to == OrderStatus.Cancelled || (to == OrderStatus.Returned && restockOnReturn))
                 && StockDeductedAt is not null && StockRestoredAt is null)
        {
            stock = OrderStockAction.Restore;
        }

        Status = to;
        StatusHistory.Add(OrderStatusHistory.Change(from, to, userId, note, now));
        Payment?.FollowOrder(from, to, now);

        return new OrderStatusChange(from, to, stock);
    }

    /// <summary>Records that the units were taken out of the stock. Only once in the order's life.</summary>
    public void MarkStockDeducted(DateTimeOffset now)
    {
        if (StockDeductedAt is not null)
        {
            throw new DomainException("Le stock de cette commande a déjà été déduit.");
        }

        StockDeductedAt = now;
    }

    /// <summary>Records that the units were put back. Only once, and only after they were taken out.</summary>
    public void MarkStockRestored(DateTimeOffset now)
    {
        if (StockDeductedAt is null || StockRestoredAt is not null)
        {
            throw new DomainException("Le stock de cette commande ne peut pas être remis une seconde fois.");
        }

        StockRestoredAt = now;
    }

    /// <summary>Adds an internal comment of the staff (US-023), never shown to the customer.</summary>
    public OrderComment AddComment(string authorUserId, string authorName, string text, DateTimeOffset now)
    {
        var comment = OrderComment.Create(authorUserId, authorName, text, now);
        Comments.Add(comment);
        return comment;
    }
}
