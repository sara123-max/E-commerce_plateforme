using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The current shop's subscription, merchant side (US-056…058, US-078, D39–D44). The shop always comes from the verified
/// membership. Reading: subscription.read (every role). Choosing, renewing, withdrawing, cancelling: subscription.manage
/// (Owner only) — still allowed when the shop is read-only, so an expired shop can pay again (D39).
/// Payment is offline: a request stays Pending until the Super Admin confirms it.
/// </summary>
public class Subscriptions : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/subscriptions";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCurrentSubscription, "current").RequirePermission(Permissions.SubscriptionRead);
        groupBuilder.MapGet(GetSubscriptionHistory, "history").RequirePermission(Permissions.SubscriptionRead);
        groupBuilder.MapPost(RequestSubscription).RequirePermission(Permissions.SubscriptionManage);
        groupBuilder.MapPost(RenewSubscription, "renew").RequirePermission(Permissions.SubscriptionManage);
        groupBuilder.MapPost(CancelSubscription, "cancel").RequirePermission(Permissions.SubscriptionManage);
        groupBuilder.MapDelete(WithdrawSubscriptionRequest, "pending").RequirePermission(Permissions.SubscriptionManage);
    }

    public sealed record SubscriptionRequest(int PlanId, BillingPeriod BillingPeriod);

    public sealed record RenewRequest(BillingPeriod? BillingPeriod);

    [EndpointSummary("Current subscription")]
    [EndpointDescription(
        "current (running trial or paid period, null when over), next (a paid renewal starting later), pending (request " +
        "waiting for the payment confirmation), access (Full | ReadOnly), usage against the limits (null = unlimited), " +
        "and what the Owner can do now (canRequest, canRenew, canCancel).")]
    public static async Task<Ok<CurrentSubscriptionDto>> GetCurrentSubscription(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetCurrentSubscriptionQuery(), cancellationToken));

    [EndpointSummary("Subscription history")]
    [EndpointDescription("Every trial, request and paid period of the shop, newest first.")]
    public static async Task<Ok<IReadOnlyList<SubscriptionDto>>> GetSubscriptionHistory(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetSubscriptionHistoryQuery(), cancellationToken));

    [EndpointSummary("Choose a plan")]
    [EndpointDescription(
        "planId and billingPeriod (Monthly | Yearly). Creates a Pending request with a copy of the plan's price and limits; " +
        "the running trial or period continues. 409 when a request is already pending.")]
    public static async Task<Ok<CurrentSubscriptionDto>> RequestSubscription(
        SubscriptionRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new RequestSubscriptionCommand(request.PlanId, request.BillingPeriod), cancellationToken));

    [EndpointSummary("Renew the subscription")]
    [EndpointDescription(
        "A Pending request for the current (or last) paid plan; billingPeriod optional (default: the same). Once paid, the new " +
        "period starts when the running one ends.")]
    public static async Task<Ok<CurrentSubscriptionDto>> RenewSubscription(
        RenewRequest? request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new RenewSubscriptionCommand(request?.BillingPeriod), cancellationToken));

    [EndpointSummary("Cancel the subscription")]
    [EndpointDescription(
        "Effective at the end of the running paid period, which stays active until then. A confirmation email is sent. " +
        "Asking twice is refused.")]
    public static async Task<Ok<CurrentSubscriptionDto>> CancelSubscription(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new CancelSubscriptionCommand(), cancellationToken));

    [EndpointSummary("Withdraw the pending request")]
    [EndpointDescription("Withdraws the request that waits for its payment confirmation. 404 when there is none.")]
    public static async Task<Ok<CurrentSubscriptionDto>> WithdrawSubscriptionRequest(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new WithdrawSubscriptionRequestCommand(), cancellationToken));
}
