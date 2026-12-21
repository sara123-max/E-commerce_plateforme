using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Auth.Login;

/// <summary>
/// Switch shop (D52): a staff account that belongs to several shops opens another one. The signed-in user (access
/// token) must have an ACTIVE membership in the requested shop; the refresh-token cookie is then rotated into a token
/// bound to that shop, and a new session is issued after the same membership check as login and refresh.
/// </summary>
public sealed record SwitchStoreCommand(int StoreId, string? RefreshToken, string? IpAddress) : IRequest<IssuedSession>;

public sealed class SwitchStoreCommandHandler : IRequestHandler<SwitchStoreCommand, IssuedSession>
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IUser _user;
    private readonly IApplicationDbContext _context;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly SessionIssuer _sessions;
    private readonly AuditTrail _audit;

    public SwitchStoreCommandHandler(
        IUser user, IApplicationDbContext context, IRefreshTokenService refreshTokens, SessionIssuer sessions, AuditTrail audit)
    {
        _user = user;
        _context = context;
        _refreshTokens = refreshTokens;
        _sessions = sessions;
        _audit = audit;
    }

    public async Task<IssuedSession> Handle(SwitchStoreCommand request, CancellationToken cancellationToken)
    {
        var userId = _user.Id;
        if (string.IsNullOrEmpty(userId) || string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new AuthenticationFailedException(RefreshSessionCommandHandler.ExpiredMessage);
        }

        // Checked BEFORE the refresh token is consumed: a refused switch leaves the current session untouched.
        // The user's own membership in the requested shop (one precise row): the tenant filter is bypassed on purpose.
        var isActiveMember = await _context.StoreMembers
            .IgnoreQueryFilters(TenantFilter)
            .AnyAsync(m => m.UserId == userId && m.StoreId == request.StoreId && m.Status == MemberStatus.Active, cancellationToken);

        if (!isActiveMember)
        {
            throw new AccessDeniedException("Vous n'avez pas accès à cette boutique.");
        }

        var rotation = await _refreshTokens.RotateToStoreAsync(request.RefreshToken, request.StoreId, request.IpAddress, cancellationToken);
        if (!rotation.Succeeded)
        {
            if (rotation.Failure == RefreshFailure.Reused)
            {
                await _audit.WriteNowAsync(
                    new AuditEntry(AuditActions.RefreshTokenReused, rotation.UserId, UserName: null, request.IpAddress),
                    cancellationToken);
            }

            throw new AuthenticationFailedException(RefreshSessionCommandHandler.ExpiredMessage);
        }

        if (rotation.UserId != userId)
        {
            // The cookie belongs to another account than the access token: close the token just issued and refuse.
            await _refreshTokens.RevokeAsync(rotation.NewToken!.Token, "switch-mismatch", cancellationToken);
            throw new AuthenticationFailedException(RefreshSessionCommandHandler.ExpiredMessage);
        }

        var session = await _sessions.IssueAsync(userId, request.StoreId, request.IpAddress, cancellationToken, rotation.NewToken);

        await _audit.WriteNowAsync(
            new AuditEntry(AuditActions.StoreSwitched, userId, session.Session.User.Email ?? session.Session.User.Phone,
                request.IpAddress, request.StoreId),
            cancellationToken);

        return session;
    }
}
