using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Catalogue.Categories;

/// <summary>Create a category, at the top level (ParentId null) or under another category of the shop.</summary>
public sealed record CreateCategoryCommand(string Name, int? ParentId) : IRequest<CategoryDto>;

/// <summary>Rename and/or move a category (with its sub-categories).</summary>
public sealed record UpdateCategoryCommand(int Id, string Name, int? ParentId) : IRequest<CategoryDto>;

public sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator() => CategoryRules.Name(this, c => c.Name);
}

public sealed class UpdateCategoryCommandValidator : AbstractValidator<UpdateCategoryCommand>
{
    public UpdateCategoryCommandValidator() => CategoryRules.Name(this, c => c.Name);
}

internal static class CategoryRules
{
    public static void Name<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, string>> name) =>
        validator.RuleFor(name)
            .NotEmpty().WithMessage("Le nom de la catégorie est obligatoire.")
            .MaximumLength(Category.NameMaxLength)
            .WithMessage($"Le nom de la catégorie est trop long ({Category.NameMaxLength} caractères maximum).")
            .OverridePropertyName("name");

    /// <summary>
    /// Checks the parent (exists in THIS shop, no cycle, depth) and that no sibling has the same name.
    /// The id → parent map only contains the current shop's categories (tenant filter).
    /// </summary>
    public static async Task CheckPlacementAsync(
        IApplicationDbContext context, int? categoryId, string name, int? parentId, CancellationToken cancellationToken)
    {
        var parentOf = await context.Categories
            .Select(c => new { c.Id, c.ParentId })
            .ToDictionaryAsync(c => c.Id, c => c.ParentId, cancellationToken);

        if (parentId is not null && !parentOf.ContainsKey(parentId.Value))
        {
            throw FieldErrors.For("parentId", "La catégorie parente est introuvable.");
        }

        try
        {
            CategoryTree.EnsureValidParent(categoryId, parentId, parentOf);
        }
        catch (DomainException ex)
        {
            throw FieldErrors.For("parentId", ex.Message);
        }

        var trimmed = name.Trim().ToLower();
        var duplicate = await context.Categories.AnyAsync(
            c => c.ParentId == parentId && c.Id != (categoryId ?? 0) && c.Name.ToLower() == trimmed,
            cancellationToken);

        if (duplicate)
        {
            throw FieldErrors.For("name", "Une catégorie porte déjà ce nom à cet endroit.");
        }
    }

    public static CategoryDto ToDto(Category category, int productCount, int childCount) =>
        new(category.Id, category.Name, category.ParentId, productCount, childCount);
}

public sealed class CreateCategoryCommandHandler : IRequestHandler<CreateCategoryCommand, CategoryDto>
{
    private readonly IApplicationDbContext _context;

    public CreateCategoryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CategoryDto> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        await CategoryRules.CheckPlacementAsync(_context, categoryId: null, request.Name, request.ParentId, cancellationToken);

        // StoreId is stamped by the tenant interceptor (never taken from the request).
        var category = Category.Create(request.Name, request.ParentId);
        _context.Categories.Add(category);
        await _context.SaveChangesAsync(cancellationToken);

        return CategoryRules.ToDto(category, productCount: 0, childCount: 0);
    }
}

public sealed class UpdateCategoryCommandHandler : IRequestHandler<UpdateCategoryCommand, CategoryDto>
{
    private readonly IApplicationDbContext _context;

    public UpdateCategoryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CategoryDto> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
                       ?? throw CategoryErrors.NotFound();

        await CategoryRules.CheckPlacementAsync(_context, category.Id, request.Name, request.ParentId, cancellationToken);

        category.Rename(request.Name);
        category.MoveTo(request.ParentId);
        await _context.SaveChangesAsync(cancellationToken);

        var counts = await _context.Categories
            .Where(c => c.Id == category.Id)
            .Select(c => new { Products = c.Products.Count, Children = c.Children.Count })
            .SingleAsync(cancellationToken);

        return CategoryRules.ToDto(category, counts.Products, counts.Children);
    }
}
