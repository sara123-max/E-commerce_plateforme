using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Catalogue.Categories;

/// <summary>
/// Deletes a category. Refused while it still has sub-categories or products (brief §3.A): the merchant
/// first moves or deletes them, so nothing disappears by surprise.
/// </summary>
public sealed record DeleteCategoryCommand(int Id) : IRequest;

public sealed class DeleteCategoryCommandHandler : IRequestHandler<DeleteCategoryCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteCategoryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
                       ?? throw CategoryErrors.NotFound();

        var usage = await _context.Categories
            .Where(c => c.Id == category.Id)
            .Select(c => new { Children = c.Children.Count, Products = c.Products.Count })
            .SingleAsync(cancellationToken);

        if (usage.Children > 0)
        {
            throw new DomainException(
                $"Cette catégorie contient {usage.Children} sous-catégorie(s). Déplacez-les ou supprimez-les d'abord.");
        }

        if (usage.Products > 0)
        {
            throw new DomainException(
                $"Cette catégorie contient {usage.Products} produit(s). Changez leur catégorie avant de la supprimer.");
        }

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
