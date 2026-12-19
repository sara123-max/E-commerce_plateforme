namespace CleanArchitecture.Domain.Enums;

/// <summary>Order lifecycle (spec 4.5.1). Allowed transitions are enforced by the Order entity.</summary>
public enum OrderStatus
{
    Pending = 1,
    Confirmed = 2,
    Preparing = 3,
    Shipped = 4,
    Delivered = 5,
    Cancelled = 6,
    Returned = 7
}
