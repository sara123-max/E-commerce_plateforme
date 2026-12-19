using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Catalogue.Products;

/// <summary>Checks shared by the product and variant commands. Every query is limited to the current shop.</summary>
internal static class ProductRules
{
    public static ResourceNotFoundException NotFound() => new("Ce produit est introuvable.");

    /// <summary>A SKU is unique per shop among products AND variants (US-015).</summary>
    public static async Task EnsureSkuIsFreeAsync(
        IApplicationDbContext context, string sku, int? exceptProductId, int? exceptVariantId, CancellationToken cancellationToken)
    {
        string normalized;
        try
        {
            normalized = Product.NormalizeSku(sku);
        }
        catch (DomainException ex)
        {
            throw FieldErrors.For("sku", ex.Message);
        }

        var taken =
            await context.Products.AnyAsync(p => p.Sku == normalized && p.Id != (exceptProductId ?? 0), cancellationToken)
            || await context.ProductVariants.AnyAsync(v => v.Sku == normalized && v.Id != (exceptVariantId ?? 0), cancellationToken);

        if (taken)
        {
            throw FieldErrors.For("sku", "Cette référence (SKU) est déjà utilisée dans votre boutique.");
        }
    }

    public static async Task EnsureCategoryExistsAsync(IApplicationDbContext context, int? categoryId, CancellationToken cancellationToken)
    {
        if (categoryId is not null && !await context.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken))
        {
            throw FieldErrors.For("categoryId", "Cette catégorie est introuvable.");
        }
    }

    /// <summary>Every id of <paramref name="categoryId"/> and of its sub-categories (filter "in this category").</summary>
    public static async Task<List<int>> WithDescendantsAsync(IApplicationDbContext context, int categoryId, CancellationToken cancellationToken)
    {
        var parentOf = await context.Categories
            .Select(c => new { c.Id, c.ParentId })
            .ToListAsync(cancellationToken);

        var result = new List<int> { categoryId };
        for (var i = 0; i < result.Count; i++)
        {
            result.AddRange(parentOf.Where(c => c.ParentId == result[i] && !result.Contains(c.Id)).Select(c => c.Id));
        }

        return result;
    }
}
