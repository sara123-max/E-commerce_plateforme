using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Admin;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Platform administration of the shops (US-059, US-060, D19, D40). Platform permissions only (D50), re-checked in the
/// database on every request: a shop Owner never passes.
/// </summary>
public class AdminStores : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/admin/stores";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetAllStores).RequirePlatformPermission(PlatformPermissions.StoresRead);
        groupBuilder.MapGet(GetAdminStore, "{storeId:int}").RequirePlatformPermission(PlatformPermissions.StoresRead);
        groupBuilder.MapPost(SuspendStore, "{storeId:int}/suspend").RequirePlatformPermission(PlatformPermissions.StoresSuspend);
        groupBuilder.MapPost(ReactivateStore, "{storeId:int}/activate").RequirePlatformPermission(PlatformPermissions.StoresSuspend);
        groupBuilder.MapPost(OpenStoreAccess, "{storeId:int}/access").RequirePlatformPermission(PlatformPermissions.StoresAccess);
    }

    public sealed record SuspendStoreRequest(string Reason);

    [EndpointSummary("All shops (Super Admin)")]
    [EndpointDescription(
        "search (name or subdomain), status (Active | Suspended | Closed), subscriptionState (Trial | Active | Expired), " +
        "planId, hasPendingRequest, createdFrom / createdTo, sort (Created | Name | Subdomain | Plan | Status | " +
        "SubscriptionState), descending, page, pageSize ≤ 100.")]
    public static async Task<Ok<PagedResult<AdminStoreDto>>> GetAllStores(
        [AsParameters] GetAllStoresQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("One shop (Super Admin)")]
    [EndpointDescription("Status, suspension, Owner contact, subscription (running, next, pending, history) and usage.")]
    public static async Task<Ok<AdminStoreDetailsDto>> GetAdminStore(int storeId, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetAdminStoreQuery(storeId), cancellationToken));

    [EndpointSummary("Suspend a shop (Super Admin)")]
    [EndpointDescription(
        "reason required (≤ 500). The storefront closes and the team's shop requests are refused (code store_suspended); " +
        "no data is deleted. Audited.")]
    public static async Task<Ok<AdminStoreDetailsDto>> SuspendStore(
        int storeId, SuspendStoreRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new SuspendStoreCommand(storeId, request.Reason), cancellationToken));

    [EndpointSummary("Reactivate a shop (Super Admin)")]
    [EndpointDescription("The storefront opens again only if the shop's trial or paid period is running. Audited.")]
    public static async Task<Ok<AdminStoreDetailsDto>> ReactivateStore(int storeId, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new ReactivateStoreCommand(storeId), cancellationToken));

    [EndpointSummary("Enter a shop (Super Admin support access)")]
    [EndpointDescription(
        "Returns a 15-minute access token for the shop with the Owner's permissions. No refresh token: call again when it expires. " +
        "Opening the access and every request made with it are written to the audit log.")]
    public static async Task<Ok<StoreAccessDto>> OpenStoreAccess(
        int storeId, ISender sender, HttpContext httpContext, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new OpenStoreAccessCommand(storeId, httpContext.Connection.RemoteIpAddress?.ToString()), cancellationToken));
}
