namespace CleanArchitecture.Domain.Enums;

/// <summary>
/// Where the button of a home page slide leads (D55). Always a page of the shop itself, never an outside address:
/// a merchant's banner cannot send visitors to another website.
/// </summary>
public enum HomepageLinkType
{
    /// <summary>The whole catalogue.</summary>
    Catalogue = 1,

    /// <summary>The catalogue filtered on products on promotion.</summary>
    Promotions = 2,

    /// <summary>One category of the shop (with its sub-categories).</summary>
    Category = 3,

    /// <summary>One product page of the shop.</summary>
    Product = 4
}
