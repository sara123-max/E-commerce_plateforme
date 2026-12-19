namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// Immutable trace of a critical operation (US-064..067). Never updated after it is written.
/// StoreId is null for platform-level events (only the Super Admin can see those);
/// shop events are only visible to that shop.
/// </summary>
public class AuditLog : BaseEntity
{
    // Required by EF Core.
    private AuditLog()
    {
    }

    public AuditLog(int? storeId, string? userId, string? userName, string action, string? entityType,
        string? entityId, string? oldValues, string? newValues, string? ipAddress, DateTimeOffset timestamp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        StoreId = storeId;
        UserId = userId;
        UserName = userName;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        OldValues = oldValues;
        NewValues = newValues;
        IpAddress = ipAddress;
        Timestamp = timestamp;
    }

    public int? StoreId { get; private set; }
    public string? UserId { get; private set; }
    public string? UserName { get; private set; }

    /// <summary>What happened, e.g. "Product.Deleted" or "Auth.LoginFailed".</summary>
    public string Action { get; private set; } = string.Empty;
    public string? EntityType { get; private set; }
    public string? EntityId { get; private set; }

    /// <summary>JSON snapshots (stored as PostgreSQL jsonb).</summary>
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }

    public string? IpAddress { get; private set; }
    public DateTimeOffset Timestamp { get; private set; }
}
