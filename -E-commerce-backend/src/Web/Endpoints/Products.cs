using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Application.Features.Catalogue.Variants;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Products and their variants (US-015..019). Reading: products.read (every role; the cost price only for
/// roles with products.write). Changes: products.write (Owner, Administrateur, Gestionnaire produits).
/// </summary>
public class Products : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/products";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetProducts).RequirePermission(Permissions.ProductsRead);
        groupBuilder.MapGet(GetProduct, "{id:int}").RequirePermission(Permissions.ProductsRead);
        groupBuilder.MapPost(CreateProduct).RequirePermission(Permissions.ProductsWrite);
        groupBuilder.MapPut(UpdateProduct, "{id:int}").RequirePermission(Permissions.ProductsWrite);
        groupBuilder.MapDelete(DeleteProduct, "{id:int}").RequirePermission(Permissions.ProductsWrite);

        groupBuilder.MapGet(GetVariants, "{productId:int}/variants").RequirePermission(Permissions.ProductsRead);
        groupBuilder.MapPost(CreateVariant, "{productId:int}/variants").RequirePermission(Permissions.ProductsWrite);
        groupBuilder.MapPut(UpdateVariant, "{productId:int}/variants/{variantId:int}").RequirePermission(Permissions.ProductsWrite);
        groupBuilder.MapDelete(DeleteVariant, "{productId:int}/variants/{variantId:int}").RequirePermission(Permissions.ProductsWrite);
    }

    public sealed record CreateProductRequest(
        string Name,
        string Sku,
        string? ShortDescription,
        string? Description,
        decimal Price,
        decimal? PromoPrice,
        decimal? CostPrice,
        int InitialStock,
        int? LowStockThreshold,
        int? CategoryId,
        ProductStatus? Status);

    /// <summary>No stock here: the stock only changes through stock movements.</summary>
    public sealed record UpdateProductRequest(
        string Name,
        string Sku,
        string? ShortDescription,
        string? Description,
        decimal Price,
        decimal? PromoPrice,
        decimal? CostPrice,
        int LowStockThreshold,
        int? CategoryId,
        ProductStatus Status);

    public sealed record CreateVariantRequest(string? Size, string? Color, string? Material, string Sku, decimal? Price, int InitialStock);

    public sealed record UpdateVariantRequest(string? Size, string? Color, string? Material, string Sku, decimal? Price);

    [EndpointSummary("List products")]
    [EndpointDescription(
        "Paginated (page, pageSize ≤ 100). Filters: search (name or SKU), categoryId (with its sub-categories), " +
        "status (Active, Inactive), stock (InStock, Low, OutOfStock). Sort: Newest, Name, PriceAsc, PriceDesc, StockAsc.")]
    public static async Task<Ok<PagedResult<ProductListItemDto>>> GetProducts(
        [AsParameters] GetProductsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Product details")]
    public static async Task<Ok<ProductDetailsDto>> GetProduct(int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetProductQuery(id), cancellationToken));

    [EndpointSummary("Create a product")]
    [EndpointDescription("The initial stock is recorded as a stock movement. Refused when the plan's product limit is reached.")]
    public static async Task<Created<ProductDetailsDto>> CreateProduct(
        CreateProductRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var product = await sender.Send(
            new CreateProductCommand(
                request.Name, request.Sku, request.ShortDescription, request.Description, request.Price,
                request.PromoPrice, request.CostPrice, request.InitialStock,
                request.LowStockThreshold ?? CatalogueRules.DefaultLowStockThreshold,
                request.CategoryId, request.Status ?? ProductStatus.Active),
            cancellationToken);

        return TypedResults.Created($"{RoutePrefix}/{product.Id}", product);
    }

    [EndpointSummary("Update a product")]
    public static async Task<Ok<ProductDetailsDto>> UpdateProduct(
        int id, UpdateProductRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new UpdateProductCommand(
                id, request.Name, request.Sku, request.ShortDescription, request.Description, request.Price,
                request.PromoPrice, request.CostPrice, request.LowStockThreshold, request.CategoryId, request.Status),
            cancellationToken));

    [EndpointSummary("Delete a product")]
    [EndpointDescription("Also deletes its variants, images and stock history.")]
    public static async Task<NoContent> DeleteProduct(int id, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteProductCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Variants of a product")]
    public static async Task<Ok<IReadOnlyList<VariantDto>>> GetVariants(int productId, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetVariantsQuery(productId), cancellationToken));

    [EndpointSummary("Add a variant")]
    [EndpointDescription("Refused while the product itself still has stock (the stock is then followed per variant).")]
    public static async Task<Created<VariantDto>> CreateVariant(
        int productId, CreateVariantRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var variant = await sender.Send(
            new CreateVariantCommand(productId, request.Size, request.Color, request.Material, request.Sku, request.Price, request.InitialStock),
            cancellationToken);

        return TypedResults.Created($"{RoutePrefix}/{productId}/variants/{variant.Id}", variant);
    }

    [EndpointSummary("Update a variant")]
    public static async Task<Ok<VariantDto>> UpdateVariant(
        int productId, int variantId, UpdateVariantRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new UpdateVariantCommand(productId, variantId, request.Size, request.Color, request.Material, request.Sku, request.Price),
            cancellationToken));

    [EndpointSummary("Delete a variant")]
    [EndpointDescription("Refused while the variant has stock.")]
    public static async Task<NoContent> DeleteVariant(int productId, int variantId, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteVariantCommand(productId, variantId), cancellationToken);
        return TypedResults.NoContent();
    }
}
