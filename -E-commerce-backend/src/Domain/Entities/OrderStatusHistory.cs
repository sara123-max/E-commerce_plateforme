using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>One step of an order's life (spec 4.5.1): from which status to which, when, and by whom.</summary>
public class OrderStatusHistory : BaseTenantEntity
{
    public const int NoteMaxLength = 500;

    // Required by EF Core.
    private OrderStatusHistory()
    {
    }

    public int OrderId { get; private set; }
    public Order Order { get; private set; } = null!;

    /// <summary>Null for the first line (the order was just placed).</summary>
    public OrderStatus? FromStatus { get; private set; }
    public OrderStatus ToStatus { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>The account that made the change (the customer when placing the order, staff later).</summary>
    public string? ChangedByUserId { get; private set; }

    public string? Note { get; private set; }

    /// <summary>A status change made by the shop's staff (D29).</summary>
    internal static OrderStatusHistory Change(
        OrderStatus from, OrderStatus to, string userId, string? note, DateTimeOffset now)
    {
        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmed?.Length > NoteMaxLength)
        {
            throw new DomainException($"La note est trop longue ({NoteMaxLength} caractères maximum).");
        }

        return new OrderStatusHistory
        {
            FromStatus = from,
            ToStatus = to,
            ChangedAt = now,
            ChangedByUserId = userId,
            Note = trimmed,
        };
    }

    /// <summary>First line of every order: placed by the customer, status Pending.</summary>
    public static OrderStatusHistory Initial(string customerUserId, DateTimeOffset now) => new()
    {
        FromStatus = null,
        ToStatus = OrderStatus.Pending,
        ChangedAt = now,
        ChangedByUserId = customerUserId,
        Note = "Commande passée par le client.",
    };
}
