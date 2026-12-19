using CleanArchitecture.Application.Features.ShoppingCart;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The signed-in customer's cart (D26), on the shop's own address. Every answer is the whole cart with today's
/// prices and stock. A visitor's cart lives in the browser until login, then is sent once to "merge".
/// </summary>
public class StorefrontCart : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/storefront/cart";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization().RequireStorefrontHost();

        groupBuilder.MapGet(GetMyCart);
        groupBuilder.MapPost(AddToMyCart, "items");
        groupBuilder.MapPut(UpdateMyCartItem, "items/{id:int}");
        groupBuilder.MapDelete(RemoveMyCartItem, "items/{id:int}");
        groupBuilder.MapPost(MergeIntoMyCart, "merge");
    }

    public sealed record CartQuantityRequest(int Quantity);

    [EndpointSummary("My cart")]
    [EndpointDescription("Lines with today's price and stock; a line that cannot be ordered as it is has a 'problem' message.")]
    public static async Task<Ok<CartDto>> GetMyCart(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetMyCartQuery(), cancellationToken));

    [EndpointSummary("Add to my cart")]
    [EndpointDescription("productId, variantId (required when the product has options), quantity. Refused beyond the stock available.")]
    public static async Task<Ok<CartDto>> AddToMyCart(ISender sender, AddToCartCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("Change a quantity")]
    public static async Task<Ok<CartDto>> UpdateMyCartItem(
        int id, ISender sender, CartQuantityRequest request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new UpdateCartItemCommand(id, request.Quantity), cancellationToken));

    [EndpointSummary("Remove a line")]
    public static async Task<Ok<CartDto>> RemoveMyCartItem(int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new RemoveCartItemCommand(id), cancellationToken));

    [EndpointSummary("Move the browser cart into my cart")]
    [EndpointDescription("Called once after login with the lines kept in the browser (no prices). Returns the cart and a notice for each line that could not be added as asked.")]
    public static async Task<Ok<CartMergeResultDto>> MergeIntoMyCart(
        ISender sender, MergeCartCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));
}
