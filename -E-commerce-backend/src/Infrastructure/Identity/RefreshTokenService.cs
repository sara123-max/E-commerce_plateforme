using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Identity;

/// <summary>
/// Refresh tokens (CLAUDE.md §7): 256-bit random value returned once to the client; only its SHA-256
/// hash is stored. Every use rotates it (the old one is revoked and points to its replacement).
/// Presenting an already rotated token again means it was copied: every session of the user is revoked.
/// </summary>
public sealed class RefreshTokenService : IRefreshTokenService
{
    private const int MaxIpLength = 45;

    private readonly ApplicationDbContext _context;
    private readonly JwtOptions _options;
    private readonly TimeProvider _timeProvider;

    public RefreshTokenService(ApplicationDbContext context, IOptions<JwtOptions> options, TimeProvider timeProvider)
    {
        _context = context;
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    public async Task<IssuedRefreshToken> IssueAsync(string userId, int? storeId, string? ipAddress, CancellationToken cancellationToken)
    {
        var issued = CreateToken(userId, storeId, ipAddress, out var entity);
        _context.RefreshTokens.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return issued;
    }

    public Task<RefreshRotation> RotateAsync(string rawToken, string? ipAddress, CancellationToken cancellationToken) =>
        RotateCoreAsync(rawToken, ipAddress, switchToStoreId: null, cancellationToken);

    public Task<RefreshRotation> RotateToStoreAsync(string rawToken, int storeId, string? ipAddress, CancellationToken cancellationToken) =>
        RotateCoreAsync(rawToken, ipAddress, storeId, cancellationToken);

    /// <param name="switchToStoreId">Null: the new token keeps the shop of the old one. Set: switch shop (D52).</param>
    private async Task<RefreshRotation> RotateCoreAsync(
        string rawToken, string? ipAddress, int? switchToStoreId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return RefreshRotation.Failed(RefreshFailure.Invalid);
        }

        var hash = SecureTokens.Hash(rawToken);
        var now = _timeProvider.GetUtcNow();

        var existing = await _context.RefreshTokens.AsNoTracking()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (existing is null)
        {
            return RefreshRotation.Failed(RefreshFailure.Invalid);
        }

        if (existing.RevokedAt is not null)
        {
            if (existing.ReplacedByTokenHash is not null)
            {
                // Reuse of a rotated token: someone else may hold a copy. Close every session.
                await RevokeAllForUserAsync(existing.UserId, "reuse-detected", cancellationToken);
                return RefreshRotation.Failed(RefreshFailure.Reused, existing.UserId);
            }

            return RefreshRotation.Failed(RefreshFailure.Invalid, existing.UserId);
        }

        if (existing.ExpiresAt <= now)
        {
            return RefreshRotation.Failed(RefreshFailure.Expired, existing.UserId);
        }

        // The Aspire Npgsql integration enables retries: a manual transaction must run inside the execution strategy.
        var strategy = _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            var storeId = switchToStoreId ?? existing.StoreId;
            var issued = CreateToken(existing.UserId, storeId, ipAddress, out var replacement);

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            // Conditional update: only one concurrent request can consume a given token.
            var consumed = await _context.RefreshTokens
                .Where(t => t.Id == existing.Id && t.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(t => t.RevokedAt, (DateTimeOffset?)now)
                    .SetProperty(t => t.RevokedReason, (string?)"rotated")
                    .SetProperty(t => t.ReplacedByTokenHash, (string?)replacement.TokenHash),
                    cancellationToken);

            if (consumed == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RefreshRotation.Failed(RefreshFailure.Invalid, existing.UserId);
            }

            _context.RefreshTokens.Add(replacement);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return RefreshRotation.Success(existing.UserId, storeId, issued);
        });
    }

    public async Task<RevokedSession?> RevokeAsync(string rawToken, string reason, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var hash = SecureTokens.Hash(rawToken);
        var now = _timeProvider.GetUtcNow();

        var session = await _context.RefreshTokens
            .Where(t => t.TokenHash == hash && t.RevokedAt == null)
            .Select(t => new RevokedSession(t.UserId, t.StoreId))
            .FirstOrDefaultAsync(cancellationToken);
        if (session is null)
        {
            return null;
        }

        var closed = await _context.RefreshTokens
            .Where(t => t.TokenHash == hash && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.RevokedAt, (DateTimeOffset?)now)
                .SetProperty(t => t.RevokedReason, (string?)reason),
                cancellationToken);

        // Two logouts at the same time: only the one that closed the session reports it.
        return closed > 0 ? session : null;
    }

    public async Task RevokeAllForUserAsync(string userId, string reason, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        await _context.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.RevokedAt, (DateTimeOffset?)now)
                .SetProperty(t => t.RevokedReason, (string?)reason),
                cancellationToken);
    }

    private IssuedRefreshToken CreateToken(string userId, int? storeId, string? ipAddress, out RefreshToken entity)
    {
        var raw = SecureTokens.NewToken();
        var now = _timeProvider.GetUtcNow();
        var expiresAt = now.AddDays(_options.RefreshTokenDays);
        var ip = ipAddress is { Length: > MaxIpLength } ? ipAddress[..MaxIpLength] : ipAddress;

        entity = new RefreshToken(userId, SecureTokens.Hash(raw), storeId, now, expiresAt, ip);
        return new IssuedRefreshToken(raw, expiresAt);
    }
}
