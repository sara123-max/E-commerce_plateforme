using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Constants;

namespace CleanArchitecture.Application.Features.Auth.Login;

/// <summary>New access token from the refresh-token cookie. The refresh token is rotated every time.</summary>
public sealed record RefreshSessionCommand(string? RefreshToken, string? IpAddress) : IRequest<IssuedSession>;

public sealed class RefreshSessionCommandHandler : IRequestHandler<RefreshSessionCommand, IssuedSession>
{
    public const string ExpiredMessage = "Votre session a expiré. Veuillez vous reconnecter.";

    private readonly IRefreshTokenService _refreshTokens;
    private readonly IUserAccounts _accounts;
    private readonly SessionIssuer _sessions;
    private readonly AuditTrail _audit;

    public RefreshSessionCommandHandler(
        IRefreshTokenService refreshTokens, IUserAccounts accounts, SessionIssuer sessions, AuditTrail audit)
    {
        _refreshTokens = refreshTokens;
        _accounts = accounts;
        _sessions = sessions;
        _audit = audit;
    }

    private async Task RevokeAllAsync(string userId, string reason, string? ipAddress, CancellationToken ct)
    {
        await _refreshTokens.RevokeAllForUserAsync(userId, reason, ct);
        await _audit.WriteNowAsync(
            new AuditEntry(AuditActions.SessionsRevoked, userId, UserName: null, ipAddress, NewValues: AuditTrail.Details(new { reason })),
            ct);
    }

    public async Task<IssuedSession> Handle(RefreshSessionCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new AuthenticationFailedException(ExpiredMessage);
        }

        var rotation = await _refreshTokens.RotateAsync(request.RefreshToken, request.IpAddress, cancellationToken);
        if (!rotation.Succeeded)
        {
            if (rotation.Failure == RefreshFailure.Reused)
            {
                // Security event: an old token came back (possible theft). Every session was revoked.
                await _audit.WriteNowAsync(
                    new AuditEntry(AuditActions.RefreshTokenReused, rotation.UserId, UserName: null, request.IpAddress),
                    cancellationToken);
            }

            throw new AuthenticationFailedException(ExpiredMessage);
        }

        var userId = rotation.UserId!;
        var account = await _accounts.GetAccountAsync(userId, cancellationToken);

        if (account is null || account.IsDisabled)
        {
            await RevokeAllAsync(userId, "account-disabled", request.IpAddress, cancellationToken);
            throw new AuthenticationFailedException(ExpiredMessage);
        }

        try
        {
            return await _sessions.IssueAsync(userId, rotation.StoreId, request.IpAddress, cancellationToken, rotation.NewToken);
        }
        catch (AccessDeniedException)
        {
            // Membership disabled or removed since login: the session ends.
            await RevokeAllAsync(userId, "membership-inactive", request.IpAddress, cancellationToken);
            throw new AuthenticationFailedException(ExpiredMessage);
        }
    }
}

/// <summary>Logout: closes the session of this refresh token (other devices stay connected).</summary>
public sealed record LogoutCommand(string? RefreshToken) : IRequest;

public sealed class LogoutCommandHandler : IRequestHandler<LogoutCommand>
{
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IUserAccounts _accounts;
    private readonly AuditTrail _audit;

    public LogoutCommandHandler(IRefreshTokenService refreshTokens, IUserAccounts accounts, AuditTrail audit)
    {
        _refreshTokens = refreshTokens;
        _accounts = accounts;
        _audit = audit;
    }

    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return;
        }

        // US-064: every logout is traced (account, shop, time, IP) — never the token itself.
        var session = await _refreshTokens.RevokeAsync(request.RefreshToken, "logout", cancellationToken);
        if (session is not null)
        {
            var account = await _accounts.GetAccountAsync(session.UserId, cancellationToken);
            await _audit.WriteNowAsync(
                new AuditEntry(AuditActions.Logout, session.UserId, account?.Email ?? account?.Phone, IpAddress: null, session.StoreId),
                cancellationToken);
        }
    }
}
