namespace CleanArchitecture.Application.Features.Catalogue.Categories;

/// <summary>A category in the flat list (the frontend builds the tree from ParentId).</summary>
public sealed record CategoryDto(int Id, string Name, int? ParentId, int ProductCount, int ChildCount);

public sealed record CategoryChildDto(int Id, string Name);

public sealed record CategoryDetailsDto(
    int Id, string Name, int? ParentId, string? ParentName, int ProductCount, IReadOnlyList<CategoryChildDto> Children);
