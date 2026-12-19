using CleanArchitecture.Application.Features.Coupons;
using CleanArchitecture.Application.Features.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Checkout (US-043..045, D8, D26): a signed-in customer of THIS shop turns their cart into a cash-on-delivery order.
/// No online payment of any kind. Prices, stock and the delivery fee come from the server.
/// </summary>
public class StorefrontCheckout : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/storefront/checkout";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization().RequireStorefrontHost();

        groupBuilder.MapPost(PlaceMyOrder);
        groupBuilder.MapPost(CheckMyCoupon, "coupon");
    }

    [EndpointSummary("Place the order (cash on delivery)")]
    [EndpointDescription(
        "idempotencyKey (a new random id per checkout page; sending it again returns the same order), addressId (one of " +
        "the customer's addresses), deliveryMethodId (an active method that delivers to the address's governorate; free from its threshold, compared after the discount), optional note, optional couponCode (400 on couponCode when not valid). Status Pending, payment on delivery. " +
        "400 when the cart is empty or changed (stock, product removed): reload the cart.")]
    public static async Task<Ok<OrderPlacedDto>> PlaceMyOrder(ISender sender, PlaceOrderCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    public sealed record CheckCouponRequest(string Code);

    [EndpointSummary("Check a promo code")]
    [EndpointDescription(
        "Is the code valid today, and what discount does it give on my cart? 400 on couponCode with the reason " +
        "(unknown, not started, expired, used up, switched off). Nothing is reserved: the order checks it again.")]
    public static async Task<Ok<CouponPreviewDto>> CheckMyCoupon(
        CheckCouponRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new CheckMyCouponQuery(request.Code), cancellationToken));
}
