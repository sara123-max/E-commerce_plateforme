namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// The order life cycle (spec 4.5.1, decision D29). Only these moves are possible; Cancelled and Returned are final
/// and no step can be skipped.
/// </summary>
public static class OrderWorkflow
{
    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus[]> Next = new Dictionary<OrderStatus, OrderStatus[]>
    {
        [OrderStatus.Pending] = [OrderStatus.Confirmed, OrderStatus.Cancelled],
        [OrderStatus.Confirmed] = [OrderStatus.Preparing, OrderStatus.Cancelled],
        [OrderStatus.Preparing] = [OrderStatus.Shipped, OrderStatus.Cancelled],
        // Returned from Shipped = the customer refused the parcel.
        [OrderStatus.Shipped] = [OrderStatus.Delivered, OrderStatus.Returned],
        [OrderStatus.Delivered] = [OrderStatus.Returned],
        [OrderStatus.Cancelled] = [],
        [OrderStatus.Returned] = [],
    };

    /// <summary>The statuses an order in <paramref name="status"/> can move to (empty when final).</summary>
    public static IReadOnlyList<OrderStatus> NextStatuses(OrderStatus status) =>
        Next.TryGetValue(status, out var next) ? next : Array.Empty<OrderStatus>();

    public static bool CanMove(OrderStatus from, OrderStatus to) => NextStatuses(from).Contains(to);

    /// <summary>French name of a status, for messages.</summary>
    public static string Label(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "En attente",
        OrderStatus.Confirmed => "Confirmée",
        OrderStatus.Preparing => "En préparation",
        OrderStatus.Shipped => "Expédiée",
        OrderStatus.Delivered => "Livrée",
        OrderStatus.Cancelled => "Annulée",
        OrderStatus.Returned => "Retournée",
        _ => status.ToString(),
    };
}

/// <summary>What must happen to the stock because of a status change (D30). Done by the caller, in the same transaction.</summary>
public enum OrderStockAction
{
    None = 0,
    /// <summary>The order was confirmed: take its units out of the stock (once).</summary>
    Deduct = 1,
    /// <summary>A confirmed order was cancelled, or returned with "Remettre en stock": put its units back (once).</summary>
    Restore = 2,
}

public sealed record OrderStatusChange(OrderStatus From, OrderStatus To, OrderStockAction Stock);
