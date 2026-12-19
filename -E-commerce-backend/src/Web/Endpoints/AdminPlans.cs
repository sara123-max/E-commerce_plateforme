using CleanArchitecture.Application.Features.Plans;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Plan management by the platform administrator (US-055, US-061, D42). Platform permissions only (D50): a shop role
/// never passes. Changes apply to future requests; running subscriptions keep their copy. Plans are never deleted.
/// </summary>
public class AdminPlans : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/admin/plans";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetAdminPlans).RequirePlatformPermission(PlatformPermissions.PlansRead);
        groupBuilder.MapPost(CreatePlan).RequirePlatformPermission(PlatformPermissions.PlansWrite);
        groupBuilder.MapPut(UpdatePlan, "{id:int}").RequirePlatformPermission(PlatformPermissions.PlansWrite);
        groupBuilder.MapPatch(SetPlanStatus, "{id:int}/status").RequirePlatformPermission(PlatformPermissions.PlansWrite);
    }

    public sealed record PlanRequest(
        string Name, decimal MonthlyPrice, decimal YearlyPrice, int? MaxProducts, int? MaxUsers, int SortOrder, bool? IsActive);

    public sealed record PlanStatusRequest(bool IsActive);

    [EndpointSummary("All plans (Super Admin)")]
    [EndpointDescription("Active and inactive plans, with the number of running paid subscriptions and pending requests.")]
    public static async Task<Ok<IReadOnlyList<AdminPlanDto>>> GetAdminPlans(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetAdminPlansQuery(), cancellationToken));

    [EndpointSummary("Create a plan (Super Admin)")]
    [EndpointDescription(
        "name (2–50, unique), monthlyPrice and yearlyPrice (> 0, TND, 3 decimals), maxProducts / maxUsers (≥ 1, null = unlimited), " +
        "sortOrder, isActive (default true).")]
    public static async Task<Created<AdminPlanDto>> CreatePlan(PlanRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var plan = await sender.Send(
            new CreatePlanCommand(
                request.Name, request.MonthlyPrice, request.YearlyPrice, request.MaxProducts, request.MaxUsers, request.SortOrder,
                request.IsActive ?? true),
            cancellationToken);
        return TypedResults.Created($"{RoutePrefix}/{plan.Plan.Id}", plan);
    }

    [EndpointSummary("Update a plan (Super Admin)")]
    [EndpointDescription("Same fields as create (isActive ignored: use the status endpoint). Running subscriptions are not changed.")]
    public static async Task<Ok<AdminPlanDto>> UpdatePlan(
        int id, PlanRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new UpdatePlanCommand(
                id, request.Name, request.MonthlyPrice, request.YearlyPrice, request.MaxProducts, request.MaxUsers, request.SortOrder),
            cancellationToken));

    [EndpointSummary("Activate or deactivate a plan (Super Admin)")]
    [EndpointDescription("A deactivated plan cannot be chosen or renewed; running subscriptions on it continue until their end.")]
    public static async Task<Ok<AdminPlanDto>> SetPlanStatus(
        int id, PlanStatusRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new SetPlanStatusCommand(id, request.IsActive), cancellationToken));
}
