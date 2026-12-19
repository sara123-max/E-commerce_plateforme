using System.Security.Claims;
using System.Text.Json;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Infrastructure.Tenancy;

namespace CleanArchitecture.Web.Infrastructure;

/// <summary>
/// Resolves the current shop once per request (after authentication, before authorization)
/// and stores it in <see cref="ITenantContext"/>. See <see cref="TenantResolver"/> for the rules.
/// Every request made by the Super Admin inside a shop (support access, D19) is written to the
/// audit log BEFORE it runs; if the log cannot be written, the request fails.
/// </summary>
public sealed class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context, TenantResolver resolver, ITenantContext tenantContext, ICurrentMembership membership, AuditTrail audit)
    {
        var resolution = await resolver.ResolveAsync(context.Request.Host.Host, context.User, context.RequestAborted);

        switch (resolution.Status)
        {
            case TenantResolutionStatus.Resolved:
                tenantContext.SetStore(resolution.StoreId!.Value);
                if (resolution.IsPlatformAdmin)
                {
                    membership.SetPlatformAdminAccess();
                    await audit.WriteNowAsync(
                        new AuditEntry(
                            AuditActions.PlatformAdminRequest,
                            context.User.FindFirstValue(ClaimTypes.NameIdentifier),
                            UserName: null,
                            context.Connection.RemoteIpAddress?.ToString(),
                            resolution.StoreId,
                            EntityType: "HttpRequest",
                            // Method and path only: bodies and query strings may hold personal data or secrets.
                            NewValues: JsonSerializer.Serialize(new { method = context.Request.Method, path = context.Request.Path.Value })),
                        context.RequestAborted);
                }
                else if (resolution.Role is { } role)
                {
                    membership.SetRole(role);
                    // D39 / D40: read-only or suspended shop. Enforced by the permission handler, per request.
                    membership.SetAccess(resolution.Access);
                }

                break;

            case TenantResolutionStatus.StoreNotFound:
                await Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Boutique introuvable.")
                    .ExecuteAsync(context);
                return;

            case TenantResolutionStatus.StoreUnavailable:
                // 503 (not 403): the shop exists but is closed for now (suspended, or subscription not usable — D25).
                await Results.Problem(
                        statusCode: StatusCodes.Status503ServiceUnavailable,
                        title: "Boutique indisponible.",
                        detail: "Cette boutique est momentanément indisponible.")
                    .ExecuteAsync(context);
                return;

            case TenantResolutionStatus.Forbidden:
                await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Accès refusé à cette boutique.")
                    .ExecuteAsync(context);
                return;
        }

        await _next(context);
    }
}
