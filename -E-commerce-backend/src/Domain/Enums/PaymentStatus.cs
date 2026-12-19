namespace CleanArchitecture.Domain.Enums;

/// <summary>Status of a payment. With cash on delivery, Pending becomes Paid when the order is delivered.</summary>
public enum PaymentStatus
{
    Pending = 1,
    Paid = 2,
    Refunded = 3,
    Failed = 4
}
