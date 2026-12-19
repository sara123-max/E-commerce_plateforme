using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Application.Features.Catalogue.Categories;

/// <summary>
/// Every category of the current shop, as a flat list ordered by name (US-014). A shop has a few dozen
/// categories at most, and a tree cannot be cut into pages, so this list is not paginated.
/// </summary>
public sealed record GetCategoriesQuery : IRequest<IReadOnlyList<CategoryDto>>;

public sealed class GetCategoriesQueryHandler : IRequestHandler<GetCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    private readonly IApplicationDbContext _context;

    public GetCategoriesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CategoryDto>> Handle(GetCategoriesQuery request, CancellationToken cancellationToken) =>
        // Tenant filter: only the current shop's categories (and counts) are visible.
        await _context.Categories
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.ParentId, c.Products.Count, c.Children.Count))
            .ToListAsync(cancellationToken);
}

public sealed record GetCategoryQuery(int Id) : IRequest<CategoryDetailsDto>;

public sealed class GetCategoryQueryHandler : IRequestHandler<GetCategoryQuery, CategoryDetailsDto>
{
    private readonly IApplicationDbContext _context;

    public GetCategoryQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CategoryDetailsDto> Handle(GetCategoryQuery request, CancellationToken cancellationToken)
    {
        var category = await _context.Categories
            .Where(c => c.Id == request.Id)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.ParentId,
                ParentName = c.Parent != null ? c.Parent.Name : null,
                ProductCount = c.Products.Count,
                Children = c.Children.OrderBy(child => child.Name).Select(child => new CategoryChildDto(child.Id, child.Name)).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw CategoryErrors.NotFound();

        return new CategoryDetailsDto(
            category.Id, category.Name, category.ParentId, category.ParentName, category.ProductCount, category.Children);
    }
}

internal static class CategoryErrors
{
    public static ResourceNotFoundException NotFound() => new("Cette catégorie est introuvable.");
}
