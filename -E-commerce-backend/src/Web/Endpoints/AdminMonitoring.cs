using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Monitoring;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>Platform monitoring (US-062, D47): real measures only, Super Admin (platform.monitoring.read).</summary>
public class AdminMonitoring : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/admin/monitoring";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetPlatformMonitoring).RequirePlatformPermission(PlatformPermissions.MonitoringRead);
    }

    [EndpointSummary("Platform monitoring (Super Admin)")]
    [EndpointDescription(
        "API process (CPU % over 250 ms, memory), database size, requests since the API start, and per shop: products, " +
        "orders, customers, members, image storage (null when not measurable) and requests. notMeasured lists what " +
        "this installation cannot measure. Shops sorted by requests; search, page, pageSize ≤ 100.")]
    public static async Task<Ok<MonitoringDto>> GetPlatformMonitoring(
        [AsParameters] GetMonitoringQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));
}

/// <summary>System logs (US-063, D48): Warning and above, cleaned of secrets, kept 30 days. Super Admin only.</summary>
public class AdminSystemLogs : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/admin/logs";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetSystemLogs).RequirePlatformPermission(PlatformPermissions.MonitoringRead);
    }

    [EndpointSummary("System logs (Super Admin)")]
    [EndpointDescription(
        "Newest first. level: Warning (default, everything kept), Error or Critical = this level and above; storeId; " +
        "from / to; search (message or category); page, pageSize ≤ 100.")]
    public static async Task<Ok<PagedResult<SystemLogDto>>> GetSystemLogs(
        [AsParameters] GetSystemLogsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));
}
