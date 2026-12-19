namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// Refresh token of a user session (used from Phase 2). Only a hash of the token is stored,
/// never the token itself. Rotated on every use; a reused revoked token signals theft.
/// </summary>
public class RefreshToken : BaseEntity
{
    // Required by EF Core.
    private RefreshToken()
    {
    }

    public RefreshToken(string userId, string tokenHash, int? storeId, DateTimeOffset createdAt,
        DateTimeOffset expiresAt, string? createdByIp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        if (expiresAt <= createdAt)
        {
            throw new ArgumentException("A refresh token must expire after its creation.", nameof(expiresAt));
        }

        UserId = userId;
        TokenHash = tokenHash;
        StoreId = storeId;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        CreatedByIp = createdByIp;
    }

    /// <summary>ASP.NET Identity user id.</summary>
    public string UserId { get; private set; } = string.Empty;
    public string TokenHash { get; private set; } = string.Empty;

    /// <summary>Shop the session was opened for (null for the platform Super Admin).</summary>
    public int? StoreId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public string? CreatedByIp { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    public string? RevokedReason { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public void Revoke(DateTimeOffset now, string reason, string? replacedByTokenHash = null)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevokedReason = reason;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
