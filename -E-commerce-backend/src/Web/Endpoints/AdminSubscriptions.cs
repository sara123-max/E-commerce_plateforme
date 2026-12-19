using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Admin;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Subscriptions and billing of every shop (US-056, US-061, D2, D41). Platform permissions only (D50). There is no
/// payment gateway: the Super Admin checks the payment received outside the platform, then confirms it here.
/// </summary>
public class AdminSubscriptions : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/admin/subscriptions";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetAdminSubscriptions).RequirePlatformPermission(PlatformPermissions.SubscriptionsRead);
        groupBuilder.MapGet(GetPendingSubscriptions, "pending").RequirePlatformPermission(PlatformPermissions.SubscriptionsRead);
        groupBuilder.MapGet(GetAdminSubscription, "{id:int}").RequirePlatformPermission(PlatformPermissions.SubscriptionsRead);
        groupBuilder.MapPost(ConfirmSubscriptionPayment, "{id:int}/confirm-payment")
            .RequirePlatformPermission(PlatformPermissions.SubscriptionsConfirm);
    }

    public sealed record ConfirmPaymentRequest(decimal? AmountPaid, string? Note);

    [EndpointSummary("Subscriptions of every shop (Super Admin)")]
    [EndpointDescription(
        "search (shop name or subdomain), status (Trial | Pending | Active | Expired | Cancelled), storeId, planId, " +
        "billingPeriod, cancellationRequested, endsBefore, page, pageSize ≤ 100. Newest first; Pending: oldest first.")]
    public static async Task<Ok<PagedResult<AdminSubscriptionDto>>> GetAdminSubscriptions(
        [AsParameters] GetAdminSubscriptionsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Payments waiting for confirmation (Super Admin)")]
    [EndpointDescription("Pending requests, oldest first. page, pageSize ≤ 100.")]
    public static async Task<Ok<PagedResult<AdminSubscriptionDto>>> GetPendingSubscriptions(
        int? page, int? pageSize, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new GetAdminSubscriptionsQuery(page, pageSize, Status: SubscriptionStatus.Pending), cancellationToken));

    [EndpointSummary("One subscription (Super Admin)")]
    [EndpointDescription("With its limits, who requested / confirmed / cancelled it, and the internal payment note.")]
    public static async Task<Ok<AdminSubscriptionDetailsDto>> GetAdminSubscription(int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetAdminSubscriptionQuery(id), cancellationToken));

    [EndpointSummary("Confirm an offline payment (Super Admin)")]
    [EndpointDescription(
        "The Pending request becomes Active: from now (trial or other plan replaced), or from the end of the running period " +
        "for a renewal of the same plan. amountPaid optional (default: the price in the request), note optional (≤ 500). " +
        "Recorded with the administrator and the date; audited; the Owner is notified. 409 when already confirmed or withdrawn.")]
    public static async Task<Ok<AdminSubscriptionDetailsDto>> ConfirmSubscriptionPayment(
        int id, ConfirmPaymentRequest? request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new ConfirmSubscriptionPaymentCommand(id, request?.AmountPaid, request?.Note), cancellationToken));
}
