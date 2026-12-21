using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Images;
using CleanArchitecture.Application.Features.Homepage;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Home page editor of the current shop (US-072, D55). Requires "themes.manage" in THAT shop (Owner, Administrateur).
/// The shop always comes from the server-side tenant context.
/// </summary>
public class StoreHomepage : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/store/homepage";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetHomepageEditor).RequirePermission(Permissions.ThemesManage);
        groupBuilder.MapPut(SaveHomepage, "").RequirePermission(Permissions.ThemesManage);
        groupBuilder.MapPut(SetAutomaticHomepage, "automatic").RequirePermission(Permissions.ThemesManage);

        // Bearer-token API (no authentication cookie is sent here), so the anti-forgery token that ASP.NET Core
        // asks for on form uploads is not needed.
        groupBuilder.MapPost(UploadHomepageImage, "images")
            .RequirePermission(Permissions.ThemesManage)
            .DisableAntiforgery();
        groupBuilder.MapPost(CopyProductPhoto, "images/from-product").RequirePermission(Permissions.ThemesManage);
    }

    public sealed record SaveHomepageRequest(
        IReadOnlyList<HomepageSectionInput>? Sections,
        IReadOnlyList<HomepageSlideInput>? Slides,
        IReadOnlyList<int>? FeaturedProductIds);

    [EndpointSummary("Home page (editor)")]
    [EndpointDescription(
        "Every editable section in page order with its visibility, the slides and the featured products (with their " +
        "status). IsCustomized is false while the shop shows the automatic page.")]
    public static async Task<Ok<HomepageEditorDto>> GetHomepageEditor(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetHomepageEditorQuery(), cancellationToken));

    [EndpointSummary("Publish the home page")]
    [EndpointDescription(
        "Replaces the whole page: sections (each of Slider, FeaturedProducts, Promotions, NewArrivals once, in order), " +
        "up to 5 slides (imageId from the upload, or imageIds: 2 or 3 images for a collage; optional title / text / button, " +
        "textPosition FarLeft…FarRight; the button leads to the catalogue, " +
        "the promotions, a category or a product of the shop), up to 12 featured product ids in order.")]
    public static async Task<Ok<HomepageEditorDto>> SaveHomepage(
        SaveHomepageRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new SaveHomepageCommand(request.Sections ?? [], request.Slides ?? [], request.FeaturedProductIds ?? []),
            cancellationToken));

    public sealed record SetAutomaticHomepageRequest(bool Enabled);

    public sealed record CopyProductPhotoRequest(int ProductId);

    [EndpointSummary("Use a product photo in the slider")]
    [EndpointDescription(
        "Copies the primary photo of a product of the shop into a banner image (for a collage). The same photo returns " +
        "the same copy. 404: product not in this shop; 400: the product has no photo.")]
    public static async Task<Ok<HomepageImageDto>> CopyProductPhoto(
        CopyProductPhotoRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new CopyProductPhotoToHomepageCommand(request.ProductId), cancellationToken));

    [EndpointSummary("Automatic home page on / off")]
    [EndpointDescription(
        "Enabled: visitors see the automatic page; the shop's own page is kept. Disabled: the own page is online again. " +
        "400 when the shop never published its own page. Publishing also switches the automatic page off.")]
    public static async Task<Ok<HomepageEditorDto>> SetAutomaticHomepage(
        SetAutomaticHomepageRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new SetAutomaticHomepageCommand(request.Enabled), cancellationToken));

    [EndpointSummary("Upload a banner image")]
    [EndpointDescription(
        "multipart/form-data with one field \"file\": JPG or PNG, 5 MB at most. Reduced to 1920 px. Use its id in a slide, " +
        "then publish: an image no published slide uses is deleted after 24 hours.")]
    public static async Task<Created<HomepageImageDto>> UploadHomepageImage(
        IFormFile? file, ISender sender, CancellationToken cancellationToken)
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

        var image = await sender.Send(new UploadHomepageImageCommand(file.FileName, content), cancellationToken);

        return TypedResults.Created($"{RoutePrefix}/images/{image.Id}", image);
    }
}
