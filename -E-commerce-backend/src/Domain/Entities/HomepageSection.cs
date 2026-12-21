using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// One section of a shop's home page (US-072, D55): its type, its place and whether visitors see it.
/// A shop has each editable section once; a shop with no row keeps the automatic page (D23).
/// </summary>
public class HomepageSection : BaseTenantEntity
{
    // Required by EF Core.
    private HomepageSection()
    {
    }

    public HomepageSectionType Type { get; private set; }

    /// <summary>0 = first section of the page.</summary>
    public int Position { get; private set; }

    public bool IsVisible { get; private set; }

    public static HomepageSection Create(HomepageSectionType type, int position, bool isVisible)
    {
        if (!HomepageRules.EditableSections.Contains(type))
        {
            throw new DomainException("Cette section n'est pas disponible sur la page d'accueil.");
        }

        if (position < 0)
        {
            throw new DomainException("La position d'une section ne peut pas être négative.");
        }

        return new HomepageSection { Type = type, Position = position, IsVisible = isVisible };
    }
}
