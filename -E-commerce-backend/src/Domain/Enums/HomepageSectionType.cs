namespace CleanArchitecture.Domain.Enums;

/// <summary>Sections of the storefront home page (US-040, US-072, D55).</summary>
public enum HomepageSectionType
{
    /// <summary>Banner slides chosen by the merchant; with no slide, the automatic banner (shop name and photos).</summary>
    Slider = 1,

    /// <summary>Products picked and ordered by the merchant.</summary>
    FeaturedProducts = 2,

    /// <summary>Automatic: products with a promotional price, newest first.</summary>
    Promotions = 3,

    /// <summary>"Parcourir par catégorie" (US-083, R2): not editable yet.</summary>
    CategoryShowcase = 4,

    /// <summary>Automatic: newest products ("Nouveautés").</summary>
    NewArrivals = 5
}
