namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// The payment of an order. Cash on delivery only (D8): created Pending with the order's total. It follows the order
/// (D30): Delivered → Paid (cash collected); returned after delivery → Refunded; parcel refused or order cancelled →
/// Failed (never collected). No online payment, no card data — ever.
/// </summary>
public class Payment : BaseTenantEntity
{
    // Required by EF Core.
    private Payment()
    {
    }

    public int OrderId { get; private set; }
    public Order Order { get; private set; } = null!;

    public PaymentMethod Method { get; private set; }
    public PaymentStatus Status { get; private set; }
    public decimal Amount { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    internal void FollowOrder(OrderStatus from, OrderStatus to, DateTimeOffset now)
    {
        switch (to)
        {
            case OrderStatus.Delivered:
                Status = PaymentStatus.Paid;
                PaidAt = now;
                break;
            case OrderStatus.Returned when from == OrderStatus.Delivered:
                Status = PaymentStatus.Refunded;
                break;
            case OrderStatus.Returned:
            case OrderStatus.Cancelled:
                Status = PaymentStatus.Failed;
                break;
        }
    }

    public static Payment CashOnDelivery(decimal amount) => new()
    {
        Method = PaymentMethod.CashOnDelivery,
        Status = PaymentStatus.Pending,
        Amount = amount,
    };
}
