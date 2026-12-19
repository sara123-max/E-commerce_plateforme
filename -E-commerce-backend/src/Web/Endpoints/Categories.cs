using CleanArchitecture.Application.Features.Catalogue.Categories;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Categories of the current shop (US-014). Reading: products.read (every role); changes: categories.write
/// (Owner, Administrateur, Gestionnaire produits). The shop always comes from the server-side tenant context.
/// </summary>
public class Categories : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/categories";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCategories).RequirePermission(Permissions.ProductsRead);
        groupBuilder.MapGet(GetCategory, "{id:int}").RequirePermission(Permissions.ProductsRead);
        groupBuilder.MapPost(CreateCategory).RequirePermission(Permissions.CategoriesWrite);
        groupBuilder.MapPut(UpdateCategory, "{id:int}").RequirePermission(Permissions.CategoriesWrite);
        groupBuilder.MapDelete(DeleteCategory, "{id:int}").RequirePermission(Permissions.CategoriesWrite);
    }

    /// <summary>Body of create / update. ParentId null = top-level category.</summary>
    public sealed record CategoryRequest(string Name, int? ParentId);

    [EndpointSummary("List categories")]
    [EndpointDescription("Every category of the current shop (flat list with parentId; build the tree on the client).")]
    public static async Task<Ok<IReadOnlyList<CategoryDto>>> GetCategories(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetCategoriesQuery(), cancellationToken));

    [EndpointSummary("Category details")]
    public static async Task<Ok<CategoryDetailsDto>> GetCategory(int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetCategoryQuery(id), cancellationToken));

    [EndpointSummary("Create a category")]
    public static async Task<Created<CategoryDto>> CreateCategory(
        CategoryRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var category = await sender.Send(new CreateCategoryCommand(request.Name, request.ParentId), cancellationToken);
        return TypedResults.Created($"{RoutePrefix}/{category.Id}", category);
    }

    [EndpointSummary("Rename or move a category")]
    public static async Task<Ok<CategoryDto>> UpdateCategory(
        int id, CategoryRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new UpdateCategoryCommand(id, request.Name, request.ParentId), cancellationToken));

    [EndpointSummary("Delete a category")]
    [EndpointDescription("Refused (400) while the category has sub-categories or products.")]
    public static async Task<NoContent> DeleteCategory(int id, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteCategoryCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }
}
