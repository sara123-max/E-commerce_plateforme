using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// Product category of a shop (US-014). Categories form a tree: ParentId is null for a top-level
/// category. The parent always belongs to the same shop (composite foreign key in the database).
/// </summary>
public class Category : BaseTenantEntity
{
    public const int NameMaxLength = 100;

    // Required by EF Core.
    private Category()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public int? ParentId { get; private set; }
    public Category? Parent { get; private set; }

    public ICollection<Category> Children { get; private set; } = new List<Category>();
    public ICollection<Product> Products { get; private set; } = new List<Product>();

    /// <param name="parentId">An existing category of the same shop, already checked with <see cref="CategoryTree"/>.</param>
    public static Category Create(string name, int? parentId)
    {
        var category = new Category { ParentId = parentId };
        category.Rename(name);
        return category;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Le nom de la catégorie est obligatoire.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > NameMaxLength)
        {
            throw new DomainException($"Le nom de la catégorie est trop long ({NameMaxLength} caractères maximum).");
        }

        Name = trimmed;
    }

    /// <param name="parentId">Checked beforehand with <see cref="CategoryTree.EnsureValidParent"/>.</param>
    public void MoveTo(int? parentId) => ParentId = parentId;
}

/// <summary>Tree rules of the categories: no cycle, at most <see cref="CatalogueRules.MaxCategoryDepth"/> levels.</summary>
public static class CategoryTree
{
    /// <summary>
    /// Checks that <paramref name="categoryId"/> (null for a new category) can be placed under
    /// <paramref name="newParentId"/> (null = top level).
    /// </summary>
    /// <param name="parentOf">Every category of the shop: id → parent id.</param>
    public static void EnsureValidParent(int? categoryId, int? newParentId, IReadOnlyDictionary<int, int?> parentOf)
    {
        if (newParentId is not null && newParentId == categoryId)
        {
            throw new DomainException("Une catégorie ne peut pas être sa propre catégorie parente.");
        }

        // Level of the new parent (a top-level category is level 1), walking up to the root.
        var levelsAbove = 0;
        var current = newParentId;
        while (current is not null)
        {
            if (current == categoryId)
            {
                throw new DomainException("Une catégorie ne peut pas être placée dans l'une de ses sous-catégories.");
            }

            levelsAbove++;
            if (levelsAbove > parentOf.Count)
            {
                throw new DomainException("La hiérarchie des catégories est invalide.");
            }

            current = parentOf.GetValueOrDefault(current.Value);
        }

        var subtreeHeight = categoryId is null ? 1 : HeightOf(categoryId.Value, parentOf);
        if (levelsAbove + subtreeHeight > CatalogueRules.MaxCategoryDepth)
        {
            throw new DomainException(
                $"Les catégories peuvent avoir au plus {CatalogueRules.MaxCategoryDepth} niveaux.");
        }
    }

    /// <summary>Number of levels of the subtree starting at <paramref name="categoryId"/> (1 = no children).</summary>
    public static int HeightOf(int categoryId, IReadOnlyDictionary<int, int?> parentOf)
    {
        var childrenOf = parentOf
            .Where(pair => pair.Value is not null)
            .GroupBy(pair => pair.Value!.Value)
            .ToDictionary(g => g.Key, g => g.Select(pair => pair.Key).ToList());

        var height = 0;
        var level = new List<int> { categoryId };
        var visited = new HashSet<int>();

        while (level.Count > 0 && height <= parentOf.Count)
        {
            height++;
            level = level
                .Where(visited.Add)
                .SelectMany(id => childrenOf.GetValueOrDefault(id) ?? [])
                .ToList();
        }

        return height;
    }
}
