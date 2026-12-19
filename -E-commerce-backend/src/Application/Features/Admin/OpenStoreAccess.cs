using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Admin;

/// <summary>A short access token to work inside one shop as the Super Admin. No refresh token on purpose.</summary>
public sealed record StoreAccessDto(string AccessToken, DateTimeOffset AccessTokenExpiresAt, CurrentStoreDto Store);

/// <summary>
/// Super Admin support access (decision D19, spec 4.3.2 "Accès total"): the Super Admin enters a shop with
/// the Owner's permissions. The endpoint is Super Admin only; the role is checked again here and on every
/// request made with the token (tenant resolution), and everything is written to the audit log.
/// </summary>
/// <param name="StoreId">The shop to enter, from the URL: accepted only because the caller is a verified Super Admin.</param>
public sealed record OpenStoreAccessCommand(int StoreId, string? IpAddress) : IRequest<StoreAccessDto>;

public sealed class OpenStoreAccessCommandHandler : IRequestHandler<OpenStoreAccessCommand, StoreAccessDto>
{
    private readonly IUser _user;
    private readonly IUserAccounts _accounts;
    private readonly IApplicationDbContext _context;
    private readonly IAccessTokenService _accessTokens;
    private readonly AuditTrail _audit;

    public OpenStoreAccessCommandHandler(
        IUser user, IUserAccounts accounts, IApplicationDbContext context, IAccessTokenService accessTokens, AuditTrail audit)
    {
        _user = user;
        _accounts = accounts;
        _context = context;
        _accessTokens = accessTokens;
        _audit = audit;
    }

    public async Task<StoreAccessDto> Handle(OpenStoreAccessCommand request, CancellationToken cancellationToken)
    {
        var account = await _accounts.GetAccountAsync(_user.Id ?? string.Empty, cancellationToken);
        if (account is null || account.IsDisabled)
        {
            throw new AuthenticationFailedException("Session invalide. Veuillez vous reconnecter.");
        }

        // Defence in depth: the endpoint policy already requires the role; re-check it from the database.
        if (!account.PlatformRoles.Contains(Roles.SuperAdmin))
        {
            throw new AccessDeniedException("Réservé à l'administrateur de la plateforme.");
        }

        // Stores is a platform table (no tenant filter). Any status: a suspended shop stays inspectable.
        var store = await _context.Stores
            .Where(s => s.Id == request.StoreId)
            .Select(s => new { s.Name, s.Subdomain })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(request.StoreId.ToString(CultureInfo.InvariantCulture), "Boutique");

        await _audit.WriteNowAsync(
            new AuditEntry(
                AuditActions.PlatformAdminStoreAccess, account.Id, account.Email ?? account.Phone, request.IpAddress,
                request.StoreId, EntityType: "Store", EntityId: request.StoreId.ToString(CultureInfo.InvariantCulture)),
            cancellationToken);

        var token = _accessTokens.Create(account.Id, request.StoreId, account.PlatformRoles);

        return new StoreAccessDto(
            token.Token,
            token.ExpiresAt,
            new CurrentStoreDto(
                request.StoreId, store.Name, store.Subdomain, StoreRole.Owner,
                [.. RolePermissions.For(StoreRole.Owner).Order(StringComparer.Ordinal)],
                IsPlatformAccess: true));
    }
}
