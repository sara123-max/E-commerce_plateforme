namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>The raw refresh token: returned ONCE to the client (HttpOnly cookie), never stored or logged.</summary>
public sealed record IssuedRefreshToken(string Token, DateTimeOffset ExpiresAt);

public enum RefreshFailure
{
    /// <summary>Unknown token, or a token already closed by logout.</summary>
    Invalid = 1,
    Expired = 2,
    /// <summary>An already rotated token was presented again: possible theft, every session of the user is revoked.</summary>
    Reused = 3,
}

public sealed record RefreshRotation(RefreshFailure? Failure, string? UserId, int? StoreId, IssuedRefreshToken? NewToken)
{
    public bool Succeeded => Failure is null;

    public static RefreshRotation Success(string userId, int? storeId, IssuedRefreshToken token) => new(null, userId, storeId, token);

    public static RefreshRotation Failed(RefreshFailure failure, string? userId = null) => new(failure, userId, null, null);
}

/// <summary>Refresh tokens: random, stored as a SHA-256 hash, rotated on every use, reuse detected.</summary>
public interface IRefreshTokenService
{
    Task<IssuedRefreshToken> IssueAsync(string userId, int? storeId, string? ipAddress, CancellationToken cancellationToken);

    Task<RefreshRotation> RotateAsync(string rawToken, string? ipAddress, CancellationToken cancellationToken);

    /// <summary>
    /// Switch shop (D52): same checks and rotation as <see cref="RotateAsync"/>, but the new token is bound to
    /// <paramref name="storeId"/>. The CALLER must have verified the user's active membership in that shop first.
    /// </summary>
    Task<RefreshRotation> RotateToStoreAsync(string rawToken, int storeId, string? ipAddress, CancellationToken cancellationToken);

    /// <summary>
    /// Logout: closes this session and returns whose it was (for the audit log). Unknown or already closed tokens are
    /// ignored (null).
    /// </summary>
    Task<RevokedSession?> RevokeAsync(string rawToken, string reason, CancellationToken cancellationToken);

    /// <summary>Closes every session of a user (password reset, reuse detected, account disabled).</summary>
    Task RevokeAllForUserAsync(string userId, string reason, CancellationToken cancellationToken);
}

/// <summary>The session closed by a logout: its account and shop (never the token).</summary>
public sealed record RevokedSession(string UserId, int? StoreId);
