using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Coupons;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The shop's promo codes (US-038/039, D34): coupons.manage (Owner, Administrateur). The shop always comes from the
/// token; codes are unique per shop.
/// </summary>
public class Coupons : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/coupons";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequirePermission(Permissions.CouponsManage);

        groupBuilder.MapGet(GetCoupons);
        groupBuilder.MapPost(CreateCoupon);
        groupBuilder.MapPut(UpdateCoupon, "{id:int}");
        groupBuilder.MapDelete(DeleteCoupon, "{id:int}");
    }

    public sealed record CouponRequest(
        string Code, CouponType Type, decimal Value, DateOnly? StartsOn, DateOnly? EndsOn, int? MaxUses, bool? IsActive);

    [EndpointSummary("List coupons")]
    [EndpointDescription("Newest first, with their state today (Active, Scheduled, Expired, UsedUp, Inactive). search: part of the code.")]
    public static async Task<Ok<PagedResult<CouponDto>>> GetCoupons(
        [AsParameters] GetCouponsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Create a coupon")]
    [EndpointDescription(
        "code (3–30: letters, digits, - or _; stored in capitals), type Percentage (value 0–100) or FixedAmount (TND), " +
        "optional startsOn / endsOn (shop days, both included), optional maxUses, isActive (default true).")]
    public static async Task<Created<CouponDto>> CreateCoupon(
        CouponRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var coupon = await sender.Send(
            new CreateCouponCommand(
                request.Code, request.Type, request.Value, request.StartsOn, request.EndsOn, request.MaxUses, request.IsActive ?? true),
            cancellationToken);
        return TypedResults.Created($"{RoutePrefix}/{coupon.Id}", coupon);
    }

    [EndpointSummary("Update a coupon")]
    [EndpointDescription("Same fields as create. maxUses cannot go below the uses already made.")]
    public static async Task<Ok<CouponDto>> UpdateCoupon(
        int id, CouponRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new UpdateCouponCommand(
                id, request.Code, request.Type, request.Value, request.StartsOn, request.EndsOn, request.MaxUses, request.IsActive ?? true),
            cancellationToken));

    [EndpointSummary("Delete a coupon")]
    [EndpointDescription("Only a coupon never used (400 otherwise: switch it off instead).")]
    public static async Task<NoContent> DeleteCoupon(int id, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteCouponCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }
}
