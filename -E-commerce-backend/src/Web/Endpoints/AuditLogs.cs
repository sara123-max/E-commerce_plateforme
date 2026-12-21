using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Audit;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The current shop's audit log (US-064…067, D49): audit.read (Owner, Administrateur). Only this shop's lines, including
/// the Super Admin's support-access requests made in it (D19). Read-only: audit lines are never changed.
/// </summary>
public class AuditLogs : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/audit-logs";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetShopAuditLogs).RequirePermission(Permissions.AuditRead);
    }

    [EndpointSummary("Shop audit log")]
    [EndpointDescription(
        "Newest first. action: exact (\"Order.StatusChanged\") or a family ending with a dot (\"Auth.\", \"Data.\"); " +
        "entityType + entityId (e.g. Order + 1001 = the full trace of an order); userId; from / to; page, pageSize ≤ 100.")]
    public static async Task<Ok<PagedResult<AuditLogDto>>> GetShopAuditLogs(
        [AsParameters] GetShopAuditLogsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));
}

/// <summary>The whole audit log, every shop and the platform events (Super Admin, D49, D50).</summary>
public class AdminAuditLogs : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/admin/audit-logs";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetPlatformAuditLogs).RequirePlatformPermission(PlatformPermissions.AuditRead);
    }

    [EndpointSummary("Platform audit log (Super Admin)")]
    [EndpointDescription(
        "Same filters as the shop log, plus storeId (one shop) or platformOnly=true (events without a shop). Newest first.")]
    public static async Task<Ok<PagedResult<AuditLogDto>>> GetPlatformAuditLogs(
        [AsParameters] GetPlatformAuditLogsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));
}
