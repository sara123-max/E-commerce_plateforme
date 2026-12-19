using System.Security.Claims;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Web.Infrastructure.Authorization;

/// <summary>Names of the authorization policies used by the endpoints.</summary>
public static class AuthorizationPolicies
{
    /// <summary>
    /// Platform administrator only (kept for compatibility; Phase 6 endpoints use platform permissions, D50).
    /// A shop Owner never satisfies it.
    /// </summary>
    public const string SuperAdmin = "SuperAdmin";

    public const string PermissionPrefix = "permission:";

    public const string PlatformPermissionPrefix = "platform-permission:";

    public static string ForPermission(string permission) => PermissionPrefix + permission;

    public static string ForPlatformPermission(string permission) => PlatformPermissionPrefix + permission;
}

/// <summary>Requires one shop permission (e.g. "products.write") in the CURRENT shop.</summary>
public sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(string permission)
    {
        Permission = permission;
    }

    public string Permission { get; }
}

/// <summary>Why a shop request was refused although the role has the permission (D39, D40).</summary>
public sealed class ShopAccessFailure : AuthorizationFailureReason
{
    public ShopAccessFailure(IAuthorizationHandler handler, ShopAccess access)
        : base(handler, access == ShopAccess.Suspended ? ShopAccessCodes.Suspended : ShopAccessCodes.SubscriptionInactive)
    {
        Access = access;
    }

    public ShopAccess Access { get; }
}

/// <summary>
/// Succeeds only when: the user is authenticated, a shop was resolved server-side for the request,
/// and the user's role IN THAT SHOP (loaded from the database by the tenant resolution) grants the
/// permission. A role in another shop or a forged claim never grant shop permissions. The SuperAdmin role
/// alone does not either: the Super Admin must open a support access to a shop first (D19, audited).
/// Then the shop's state (read from the database on every request, D39 / D40):
/// - suspended shop: every request of its team is refused (the Super Admin's support access still works);
/// - trial / subscription over: reading only; changes are refused except the subscription itself.
/// </summary>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    private static readonly HashSet<string> ReadMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD", "OPTIONS" };

    private readonly ITenantContext _tenantContext;
    private readonly ICurrentMembership _membership;

    public PermissionAuthorizationHandler(ITenantContext tenantContext, ICurrentMembership membership)
    {
        _tenantContext = tenantContext;
        _membership = membership;
    }

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true
            || !_tenantContext.HasStore
            || !_membership.HasPermission(requirement.Permission))
        {
            return Task.CompletedTask;
        }

        if (!_membership.IsPlatformAdmin)
        {
            if (_membership.Access == ShopAccess.Suspended)
            {
                context.Fail(new ShopAccessFailure(this, ShopAccess.Suspended));
                return Task.CompletedTask;
            }

            if (_membership.Access == ShopAccess.ReadOnly
                && requirement.Permission != Permissions.SubscriptionManage
                && !IsRead(context.Resource))
            {
                context.Fail(new ShopAccessFailure(this, ShopAccess.ReadOnly));
                return Task.CompletedTask;
            }
        }

        context.Succeed(requirement);
        return Task.CompletedTask;
    }

    /// <summary>A read request (GET / HEAD). Unknown request = not a read (fail-closed).</summary>
    private static bool IsRead(object? resource) =>
        resource is HttpContext http && ReadMethods.Contains(http.Request.Method);
}

/// <summary>Requires one platform permission (D50), e.g. "platform.subscriptions.confirm".</summary>
public sealed class PlatformPermissionRequirement : IAuthorizationRequirement
{
    public PlatformPermissionRequirement(string permission)
    {
        Permission = permission;
    }

    public string Permission { get; }
}

/// <summary>
/// Platform permissions (D50): the account's platform roles are read from the DATABASE (once per request), never from
/// the token alone — a removed role or a disabled account loses access immediately, and a forged claim is useless.
/// Shop roles never grant a platform permission.
/// </summary>
public sealed class PlatformPermissionAuthorizationHandler : AuthorizationHandler<PlatformPermissionRequirement>
{
    private readonly IUserAccounts _accounts;
    private AccountInfo? _account;
    private bool _loaded;

    public PlatformPermissionAuthorizationHandler(IUserAccounts accounts)
    {
        _accounts = accounts;
    }

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PlatformPermissionRequirement requirement)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (context.User.Identity?.IsAuthenticated != true || string.IsNullOrEmpty(userId))
        {
            return;
        }

        if (!_loaded)
        {
            _account = await _accounts.GetAccountAsync(userId, CancellationToken.None);
            _loaded = true;
        }

        if (_account is { IsDisabled: false } account
            && account.Id == userId
            && PlatformPermissions.Has(account.PlatformRoles, requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}

/// <summary>
/// Builds "permission:xxx" and "platform-permission:xxx" policies on demand, so each endpoint can declare the permission
/// it needs without registering every policy by hand. An unknown permission code fails loudly (no policy).
/// </summary>
public sealed class PermissionPolicyProvider : DefaultAuthorizationPolicyProvider
{
    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : base(options)
    {
    }

    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(AuthorizationPolicies.PermissionPrefix, StringComparison.Ordinal))
        {
            var permission = policyName[AuthorizationPolicies.PermissionPrefix.Length..];

            if (!Permissions.All.Contains(permission))
            {
                return Task.FromResult<AuthorizationPolicy?>(null);
            }

            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permission))
                .Build();

            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        if (policyName.StartsWith(AuthorizationPolicies.PlatformPermissionPrefix, StringComparison.Ordinal))
        {
            var permission = policyName[AuthorizationPolicies.PlatformPermissionPrefix.Length..];

            if (!PlatformPermissions.All.Contains(permission))
            {
                return Task.FromResult<AuthorizationPolicy?>(null);
            }

            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PlatformPermissionRequirement(permission))
                .Build();

            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return base.GetPolicyAsync(policyName);
    }
}

/// <summary>
/// Turns a refusal caused by the shop's state (D39, D40) into a 403 ProblemDetails with a French explanation and a
/// machine-readable <c>code</c> ("store_suspended" / "subscription_inactive"), so the dashboard can show the right
/// page. Every other result is handled by the default ASP.NET Core behaviour.
/// </summary>
public sealed class ShopAccessAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        var failure = authorizeResult.Forbidden
            ? authorizeResult.AuthorizationFailure?.FailureReasons.OfType<ShopAccessFailure>().FirstOrDefault()
            : null;

        if (failure is null)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        var suspended = failure.Access == ShopAccess.Suspended;
        await Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: suspended ? ShopAccessCodes.SuspendedTitle : ShopAccessCodes.SubscriptionInactiveTitle,
                detail: suspended ? ShopAccessCodes.SuspendedDetail : ShopAccessCodes.SubscriptionInactiveDetail,
                extensions: new Dictionary<string, object?> { ["code"] = failure.Message })
            .ExecuteAsync(context);
    }
}

public static class PermissionEndpointExtensions
{
    /// <summary>Protects an endpoint (or group) with a shop permission, e.g. <c>.RequirePermission(Permissions.ProductsWrite)</c>.</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(AuthorizationPolicies.ForPermission(permission));

    /// <summary>Protects an endpoint (or group) with a platform permission (D50), e.g. <c>PlatformPermissions.PlansWrite</c>.</summary>
    public static TBuilder RequirePlatformPermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(AuthorizationPolicies.ForPlatformPermission(permission));
}
