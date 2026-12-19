using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Account;

public sealed record MeDto(CurrentUserDto User, CurrentStoreDto? Store);

/// <summary>The signed-in user and the shop of the request (resolved and checked by the server).</summary>
public sealed record GetMeQuery : IRequest<MeDto>;

public sealed class GetMeQueryHandler : IRequestHandler<GetMeQuery, MeDto>
{
    private readonly IUser _user;
    private readonly IUserAccounts _accounts;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentMembership _membership;
    private readonly IApplicationDbContext _context;

    public GetMeQueryHandler(
        IUser user, IUserAccounts accounts, ITenantContext tenantContext, ICurrentMembership membership, IApplicationDbContext context)
    {
        _user = user;
        _accounts = accounts;
        _tenantContext = tenantContext;
        _membership = membership;
        _context = context;
    }

    public async Task<MeDto> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        var account = await _accounts.GetAccountAsync(_user.Id ?? string.Empty, cancellationToken)
                      ?? throw new AuthenticationFailedException("Session invalide. Veuillez vous reconnecter.");

        CurrentStoreDto? store = null;

        if (_tenantContext.StoreId is { } storeId)
        {
            var info = await _context.Stores
                .Where(s => s.Id == storeId)
                .Select(s => new { s.Name, s.Subdomain })
                .SingleAsync(cancellationToken);

            var role = _membership.Role;
            IReadOnlyList<string> permissions = role is { } r
                ? [.. RolePermissions.For(r).Order(StringComparer.Ordinal)]
                : [];

            store = new CurrentStoreDto(storeId, info.Name, info.Subdomain, role, permissions, _membership.IsPlatformAdmin);
        }

        return new MeDto(CurrentUserDto.From(account), store);
    }
}

public sealed record MembershipDto(int StoreId, string StoreName, string Subdomain, StoreRole Role, MemberStatus Status, bool IsCurrent);

/// <summary>Every shop the signed-in user belongs to (basis for a future "switch shop" menu).</summary>
public sealed record GetMyMembershipsQuery : IRequest<IReadOnlyList<MembershipDto>>;

public sealed class GetMyMembershipsQueryHandler : IRequestHandler<GetMyMembershipsQuery, IReadOnlyList<MembershipDto>>
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IUser _user;
    private readonly ITenantContext _tenantContext;
    private readonly IApplicationDbContext _context;

    public GetMyMembershipsQueryHandler(IUser user, ITenantContext tenantContext, IApplicationDbContext context)
    {
        _user = user;
        _tenantContext = tenantContext;
        _context = context;
    }

    public async Task<IReadOnlyList<MembershipDto>> Handle(GetMyMembershipsQuery request, CancellationToken cancellationToken)
    {
        var userId = _user.Id ?? string.Empty;
        var currentStoreId = _tenantContext.StoreId;

        // The user's OWN memberships across shops (filtered by UserId): the tenant filter is bypassed on purpose.
        return await _context.StoreMembers
            .IgnoreQueryFilters(TenantFilter)
            .Where(m => m.UserId == userId)
            .OrderBy(m => m.Store.Name)
            .Select(m => new MembershipDto(m.StoreId, m.Store.Name, m.Store.Subdomain, m.Role, m.Status, m.StoreId == currentStoreId))
            .ToListAsync(cancellationToken);
    }
}
