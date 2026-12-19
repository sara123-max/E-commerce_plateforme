using System.Globalization;
using System.Security.Claims;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Tenancy;

public enum TenantResolutionStatus
{
    /// <summary>Platform request (no shop): platform site, sign-up, Super Admin.</summary>
    NoTenant,
    Resolved,
    /// <summary>The subdomain does not match any shop.</summary>
    StoreNotFound,
    /// <summary>The shop exists but is suspended or closed (storefront).</summary>
    StoreUnavailable,
    /// <summary>The token's shop is invalid, does not match the subdomain, or the user is not a member/customer of it.</summary>
    Forbidden,
}

/// <param name="Role">The user's role in the shop when they are an active staff member; null otherwise.</param>
/// <param name="IsPlatformAdmin">The Super Admin works in this shop through a support access (D19).</param>
/// <param name="Access">What a staff member may do in this shop (D39, D40); Full for everyone else.</param>
public sealed record TenantResolution(
    TenantResolutionStatus Status,
    int? StoreId = null,
    StoreRole? Role = null,
    bool IsPlatformAdmin = false,
    ShopAccess Access = ShopAccess.Full);

/// <summary>
/// Works out the current shop of a request, server-side only (CLAUDE.md §5):
/// 1. storefront: the request host's subdomain must be an active shop whose subscription is usable (D25);
/// 2. authenticated user with a store_id claim: the user must be an ACTIVE member, or a non-blocked
///    customer, of that shop — the claim alone is never trusted;
/// 3. when both exist they must designate the same shop;
/// 4. an authenticated account must still exist and not be disabled;
/// 5. a Super Admin (role checked in the database, not in the token) may enter any existing shop
///    with a support access token (D19); the middleware then audits every request.
/// The member's role is loaded here, from the database, on every request, with what the team may do (D39, D40):
/// Suspended when the shop is not Active, ReadOnly when no trial / paid period is running, Full otherwise.
/// </summary>
public sealed class TenantResolver
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly ApplicationDbContext _context;
    private readonly TenancyOptions _options;
    private readonly TimeProvider _time;

    public TenantResolver(ApplicationDbContext context, IOptions<TenancyOptions> options, TimeProvider time)
    {
        _context = context;
        _options = options.Value;
        _time = time;
    }

    public async Task<TenantResolution> ResolveAsync(string? host, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        int? hostStoreId = null;

        var subdomain = SubdomainParser.GetShopSubdomain(host, _options.RootDomains);
        if (subdomain is not null)
        {
            // Stores is a platform table (not tenant-filtered).
            var store = await _context.Stores.AsNoTracking()
                .Where(s => s.Subdomain == subdomain)
                .Select(s => new { s.Id, s.Status })
                .FirstOrDefaultAsync(cancellationToken);

            if (store is null)
            {
                return new TenantResolution(TenantResolutionStatus.StoreNotFound);
            }

            if (store.Status != StoreStatus.Active)
            {
                return new TenantResolution(TenantResolutionStatus.StoreUnavailable);
            }

            // D25: the storefront is open only while a trial or a paid period of the shop is running (a request waiting
            // for its payment does not count, and does not close the shop either — D41).
            if (!await HasRunningSubscriptionAsync(store.Id, cancellationToken))
            {
                return new TenantResolution(TenantResolutionStatus.StoreUnavailable);
            }

            hostStoreId = store.Id;
        }

        var isAuthenticated = user.Identity?.IsAuthenticated == true;
        var userId = isAuthenticated ? user.FindFirstValue(ClaimTypes.NameIdentifier) : null;

        if (isAuthenticated)
        {
            // A valid token is not enough: the account must still exist and be enabled.
            if (string.IsNullOrEmpty(userId)
                || !await _context.Users.AnyAsync(u => u.Id == userId && !u.IsDisabled, cancellationToken))
            {
                return new TenantResolution(TenantResolutionStatus.Forbidden);
            }
        }

        var storeClaim = user.FindFirst(TenantClaimTypes.StoreId)?.Value;

        if (!isAuthenticated || storeClaim is null)
        {
            return hostStoreId is null
                ? new TenantResolution(TenantResolutionStatus.NoTenant)
                : new TenantResolution(TenantResolutionStatus.Resolved, hostStoreId);
        }

        if (!int.TryParse(storeClaim, NumberStyles.None, CultureInfo.InvariantCulture, out var claimStoreId) || claimStoreId <= 0)
        {
            return new TenantResolution(TenantResolutionStatus.Forbidden);
        }

        if (hostStoreId is not null && hostStoreId != claimStoreId)
        {
            return new TenantResolution(TenantResolutionStatus.Forbidden);
        }

        // The current shop is not set yet, so the tenant filter would hide every row.
        // We ignore ONLY that filter, for this explicit membership check on (claimStoreId, userId).
        var memberRole = await _context.StoreMembers
            .IgnoreQueryFilters(TenantFilter)
            .Where(m => m.StoreId == claimStoreId && m.UserId == userId && m.Status == MemberStatus.Active)
            .Select(m => (StoreRole?)m.Role)
            .FirstOrDefaultAsync(cancellationToken);

        if (memberRole is not null)
        {
            return new TenantResolution(
                TenantResolutionStatus.Resolved, claimStoreId, memberRole, Access: await StaffAccessAsync(claimStoreId, cancellationToken));
        }

        // Super Admin support access (D19): the SuperAdmin role is re-read from the database on every
        // request, so removing the role or disabling the account ends the access immediately.
        // Any shop status is accepted (a suspended shop must remain inspectable by the platform).
        var isPlatformAdmin = await _context.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(_context.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
            .AnyAsync(name => name == Roles.SuperAdmin, cancellationToken);

        if (isPlatformAdmin)
        {
            return await _context.Stores.AnyAsync(s => s.Id == claimStoreId, cancellationToken)
                ? new TenantResolution(TenantResolutionStatus.Resolved, claimStoreId, StoreRole.Owner, IsPlatformAdmin: true)
                : new TenantResolution(TenantResolutionStatus.Forbidden);
        }

        var isCustomer = await _context.Customers
            .IgnoreQueryFilters(TenantFilter)
            .AnyAsync(c => c.StoreId == claimStoreId && c.UserId == userId && !c.IsBlocked, cancellationToken);

        return isCustomer
            ? new TenantResolution(TenantResolutionStatus.Resolved, claimStoreId)
            : new TenantResolution(TenantResolutionStatus.Forbidden);
    }

    /// <summary>
    /// What the team may do in the shop (D39, D40): Suspended when the platform suspended (or closed) it; ReadOnly when
    /// neither a trial nor a paid period is running; Full otherwise.
    /// </summary>
    private async Task<ShopAccess> StaffAccessAsync(int storeId, CancellationToken cancellationToken)
    {
        var status = await _context.Stores.AsNoTracking()
            .Where(s => s.Id == storeId)
            .Select(s => (StoreStatus?)s.Status)
            .FirstOrDefaultAsync(cancellationToken);

        if (status != StoreStatus.Active)
        {
            return ShopAccess.Suspended;
        }

        return await HasRunningSubscriptionAsync(storeId, cancellationToken) ? ShopAccess.Full : ShopAccess.ReadOnly;
    }

    /// <summary>
    /// A trial or paid period of the shop is running now (<see cref="Subscription.UsableAt"/>). The current shop is not set
    /// yet, so ONLY the tenant filter is ignored, for this explicit query on one shop id verified above.
    /// </summary>
    private Task<bool> HasRunningSubscriptionAsync(int storeId, CancellationToken cancellationToken) =>
        _context.Subscriptions
            .IgnoreQueryFilters(TenantFilter)
            .Where(s => s.StoreId == storeId)
            .AnyAsync(Subscription.UsableAt(_time.GetUtcNow()), cancellationToken);
}
