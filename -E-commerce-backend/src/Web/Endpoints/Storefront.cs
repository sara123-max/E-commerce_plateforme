using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Dashboard;
using CleanArchitecture.Application.Features.Delivery;
using CleanArchitecture.Application.Features.Homepage;
using CleanArchitecture.Application.Features.Storefront;
using CleanArchitecture.Domain.Constants;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Public storefront (US-040..042): open to every visitor, on the shop's own address only. The shop is the one
/// of the request host — never an id sent by the browser. Unknown shop: 404; unavailable shop (suspended,
/// subscription not usable, D25): 503.
/// </summary>
public class Storefront : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/storefront";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireStorefrontHost();

        groupBuilder.MapGet(GetStorefront);
        groupBuilder.MapGet(GetStorefrontHomepage, "homepage");
        groupBuilder.MapGet(GetStorefrontCategories, "categories");
        groupBuilder.MapGet(GetStorefrontProducts, "products");
        groupBuilder.MapGet(GetStorefrontProduct, "products/{id:int}");
        groupBuilder.MapGet(GetStorefrontGovernorates, "governorates");
        groupBuilder.MapGet(GetStorefrontDeliveryMethods, "delivery-methods");
        groupBuilder.MapPost(RecordStorefrontVisit, "visits").RequireRateLimiting(RateLimitingPolicies.Visits);
    }

    [EndpointSummary("Shop identity")]
    [EndpointDescription("Name, logo, contact and currency of the shop of the current address.")]
    public static async Task<Ok<StorefrontInfoDto>> GetStorefront(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetStorefrontQuery(), cancellationToken));

    [EndpointSummary("Home page")]
    [EndpointDescription(
        "Visible sections in page order (Slider, FeaturedProducts, Promotions, NewArrivals), the slides (none: show the " +
        "automatic banner) and the active featured products. Promotions and NewArrivals come from the catalogue.")]
    public static async Task<Ok<PublicHomepageDto>> GetStorefrontHomepage(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetPublicHomepageQuery(), cancellationToken));

    [EndpointSummary("Categories of the shop")]
    [EndpointDescription("Flat list with parentId and the number of products on sale in each category.")]
    public static async Task<Ok<IReadOnlyList<PublicCategoryDto>>> GetStorefrontCategories(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetPublicCategoriesQuery(), cancellationToken));

    [EndpointSummary("Catalogue")]
    [EndpointDescription(
        "Active products only. Filters: search (name), categoryId (with sub-categories), minPrice / maxPrice (price paid), " +
        "onSale, inStock. Sort: Newest, PriceAsc, PriceDesc, Name. Paginated (page, pageSize ≤ 100).")]
    public static async Task<Ok<PagedResult<PublicProductListItemDto>>> GetStorefrontProducts(
        [AsParameters] GetPublicProductsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Product page")]
    [EndpointDescription("Price, description, photos, variants and available stock. 404 for an inactive product.")]
    public static async Task<Ok<PublicProductDto>> GetStorefrontProduct(int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetPublicProductQuery(id), cancellationToken));

    [EndpointSummary("Governorates")]
    [EndpointDescription("The 24 Tunisian governorates accepted in a delivery address (for the address form list).")]
    public static Ok<IReadOnlyList<string>> GetStorefrontGovernorates() => TypedResults.Ok(TunisianGovernorates.All);

    [EndpointSummary("Page view (audience)")]
    [EndpointDescription(
        "Sent by the storefront on every page: visitorId (a random id the browser keeps) and productId on a product page. " +
        "Counts visits and product views for the shop's dashboard (D51). Nothing identifies the person. 204; 429 beyond " +
        "the per-IP limit.")]
    public static async Task<NoContent> RecordStorefrontVisit(
        RecordVisitCommand command, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delivery methods")]
    [EndpointDescription("The shop's active delivery methods (name, type, fee, free delivery threshold, governorates served, delay), for the checkout.")]
    public static async Task<Ok<IReadOnlyList<PublicDeliveryMethodDto>>> GetStorefrontDeliveryMethods(
        ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetPublicDeliveryMethodsQuery(), cancellationToken));
}
