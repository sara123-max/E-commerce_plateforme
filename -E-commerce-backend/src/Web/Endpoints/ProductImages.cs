using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Images;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The image gallery of a product (US-018). Reading: products.read. Changes: products.write
/// (Owner, Administrateur, Gestionnaire produits).
/// </summary>
public class ProductImages : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/products";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetProductImages, "{productId:int}/images").RequirePermission(Permissions.ProductsRead);

        // Bearer-token API (no authentication cookie is sent here), so the anti-forgery token that ASP.NET Core
        // asks for on form uploads is not needed.
        groupBuilder.MapPost(UploadProductImage, "{productId:int}/images")
            .RequirePermission(Permissions.ProductsWrite)
            .DisableAntiforgery();

        groupBuilder.MapPut(SetPrimaryProductImage, "{productId:int}/images/{imageId:int}/primary").RequirePermission(Permissions.ProductsWrite);
        groupBuilder.MapPut(ReorderProductImages, "{productId:int}/images/order").RequirePermission(Permissions.ProductsWrite);
        groupBuilder.MapDelete(DeleteProductImage, "{productId:int}/images/{imageId:int}").RequirePermission(Permissions.ProductsWrite);
    }

    public sealed record ReorderProductImagesRequest(IReadOnlyList<int> ImageIds);

    [EndpointSummary("Images of a product")]
    [EndpointDescription("In gallery order. Url: image (1600 px max), ThumbnailUrl: thumbnail (400 px max).")]
    public static async Task<Ok<IReadOnlyList<ProductImageDto>>> GetProductImages(
        int productId, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetProductImagesQuery(productId), cancellationToken));

    [EndpointSummary("Upload an image")]
    [EndpointDescription(
        "multipart/form-data with one field \"file\": JPG or PNG, 5 MB at most, 10 images per product. " +
        "The first image becomes the primary image.")]
    public static async Task<Created<ProductImageDto>> UploadProductImage(
        int productId, IFormFile? file, ISender sender, CancellationToken cancellationToken)
    {
        // Checked before reading anything into memory.
        if (file is null || file.Length == 0)
        {
            throw FieldErrors.For("file", ProductImageMessages.Missing);
        }

        if (file.Length > CatalogueRules.MaxImageBytes)
        {
            throw FieldErrors.For("file", ProductImageMessages.TooLarge);
        }

        byte[] content;
        await using (var stream = file.OpenReadStream())
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await stream.CopyToAsync(buffer, cancellationToken);
            content = buffer.ToArray();
        }

        var image = await sender.Send(new UploadProductImageCommand(productId, file.FileName, content), cancellationToken);

        return TypedResults.Created($"{RoutePrefix}/{productId}/images/{image.Id}", image);
    }

    [EndpointSummary("Make an image the primary image")]
    public static async Task<Ok<IReadOnlyList<ProductImageDto>>> SetPrimaryProductImage(
        int productId, int imageId, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new SetPrimaryProductImageCommand(productId, imageId), cancellationToken));

    [EndpointSummary("Change the order of the images")]
    [EndpointDescription("Every image id of the product, each once, in the new order.")]
    public static async Task<Ok<IReadOnlyList<ProductImageDto>>> ReorderProductImages(
        int productId, ReorderProductImagesRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new ReorderProductImagesCommand(productId, request.ImageIds ?? []), cancellationToken));

    [EndpointSummary("Delete an image")]
    [EndpointDescription("When it was the primary image, the next image becomes primary.")]
    public static async Task<NoContent> DeleteProductImage(int productId, int imageId, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteProductImageCommand(productId, imageId), cancellationToken);
        return TypedResults.NoContent();
    }
}
