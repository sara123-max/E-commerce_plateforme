using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Auth.Common;

public sealed record CurrentUserDto(string Id, string FullName, string? Email, string? Phone, UserKind Kind, bool IsSuperAdmin)
{
    internal static CurrentUserDto From(AccountInfo account) => new(
        account.Id, account.FullName, account.Email, account.Phone, account.Kind,
        account.PlatformRoles.Contains(Roles.SuperAdmin));
}

/// <summary>The shop of the session and what the user may do in it (computed on the server from the role).</summary>
/// <param name="IsPlatformAccess">The Super Admin is inside this shop through a support access (D19): the UI shows a banner.</param>
public sealed record CurrentStoreDto(
    int Id, string Name, string Subdomain, StoreRole? Role, IReadOnlyList<string> Permissions, bool IsPlatformAccess = false);

/// <summary>Body returned by login / refresh / complete-registration. The refresh token is NOT here: it travels in an HttpOnly cookie.</summary>
public sealed record AuthSessionDto(string AccessToken, DateTimeOffset AccessTokenExpiresAt, CurrentUserDto User, CurrentStoreDto? Store);

public sealed record IssuedSession(AuthSessionDto Session, IssuedRefreshToken RefreshToken);

/// <summary>Builds a session (access token + refresh token + user/shop description) for a verified user.</summary>
public sealed class SessionIssuer
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly IAccessTokenService _accessTokens;
    private readonly IRefreshTokenService _refreshTokens;

    public SessionIssuer(
        IApplicationDbContext context, IUserAccounts accounts, IAccessTokenService accessTokens, IRefreshTokenService refreshTokens)
    {
        _context = context;
        _accounts = accounts;
        _accessTokens = accessTokens;
        _refreshTokens = refreshTokens;
    }

    /// <param name="storeId">A shop id chosen by the SERVER; re-checked here against an active membership.</param>
    /// <param name="refreshToken">The rotated token on refresh; null to open a new session.</param>
    public async Task<IssuedSession> IssueAsync(
        string userId, int? storeId, string? ipAddress, CancellationToken cancellationToken, IssuedRefreshToken? refreshToken = null)
    {
        var account = await _accounts.GetAccountAsync(userId, cancellationToken)
                      ?? throw new AuthenticationFailedException("Session invalide. Veuillez vous reconnecter.");

        CurrentStoreDto? store = null;

        if (storeId is not null)
        {
            // No shop is resolved yet for this request (login, refresh): explicit check of THIS user's
            // membership in THIS shop only, so the tenant filter is bypassed for one precise row.
            var membership = await _context.StoreMembers
                .IgnoreQueryFilters(TenantFilter)
                .Where(m => m.StoreId == storeId && m.UserId == userId && m.Status == MemberStatus.Active)
                .Select(m => new { m.Role, m.Store.Name, m.Store.Subdomain })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new AccessDeniedException("Vous n'avez plus accès à cette boutique.");

            store = new CurrentStoreDto(
                storeId.Value, membership.Name, membership.Subdomain, membership.Role,
                [.. RolePermissions.For(membership.Role).Order(StringComparer.Ordinal)]);
        }

        var accessToken = _accessTokens.Create(userId, storeId, account.PlatformRoles);
        refreshToken ??= await _refreshTokens.IssueAsync(userId, storeId, ipAddress, cancellationToken);

        return new IssuedSession(
            new AuthSessionDto(accessToken.Token, accessToken.ExpiresAt, CurrentUserDto.From(account), store),
            refreshToken);
    }
}
