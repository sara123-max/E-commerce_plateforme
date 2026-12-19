using CleanArchitecture.Application.Features.Plans;
using CleanArchitecture.Application.Features.Subscriptions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The SaaS plans offered to merchants (US-055, D7). Public: the pricing page and the sign-up show them too.
/// Only active plans are listed; prices and limits come from the database.
/// </summary>
public class Plans : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/plans";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.AllowAnonymous();

        groupBuilder.MapGet(GetPlans);
        groupBuilder.MapGet(GetPlan, "{id:int}");
    }

    [EndpointSummary("Available plans")]
    [EndpointDescription("Active plans in display order. maxProducts / maxUsers null = unlimited. Prices in TND (monthly and yearly).")]
    public static async Task<Ok<IReadOnlyList<PlanDto>>> GetPlans(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetPlansQuery(), cancellationToken));

    [EndpointSummary("One plan")]
    [EndpointDescription("404 when the plan does not exist or is no longer offered.")]
    public static async Task<Ok<PlanDto>> GetPlan(int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetPlanQuery(id), cancellationToken));
}
