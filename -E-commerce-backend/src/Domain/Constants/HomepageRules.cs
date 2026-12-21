namespace CleanArchitecture.Domain.Constants;

/// <summary>Limits of the home page editor (US-072, decision D55).</summary>
public static class HomepageRules
{
    public const int MaxSlides = 5;

    /// <summary>A slide shows one image, or a collage of 2 or 3 images side by side.</summary>
    public const int MaxImagesPerSlide = 3;

    public const int MaxFeaturedProducts = 12;

    /// <summary>Number of products shown by the automatic sections (Promotions, Nouveautés).</summary>
    public const int AutomaticSectionSize = 8;

    public const int SlideTitleMaxLength = 80;
    public const int SlideTextMaxLength = 200;
    public const int ButtonLabelMaxLength = 30;

    /// <summary>Banner images are reduced to fit in this square (pixels): a wide banner keeps 1920 px.</summary>
    public const int SlideImageMaxDimension = 1920;

    /// <summary>Small copy shown in the editor (pixels).</summary>
    public const int SlideThumbnailMaxDimension = 480;

    /// <summary>
    /// Banner images kept per shop (used by the saved slides + uploaded recently): protects the server's disk
    /// against endless uploads.
    /// </summary>
    public const int MaxStoredImages = 30;

    /// <summary>An uploaded image that no saved slide uses is deleted after this delay.</summary>
    public static readonly TimeSpan UnusedImageLifetime = TimeSpan.FromDays(1);

    /// <summary>The sections the merchant can show, hide and order (each exactly once).</summary>
    public static readonly IReadOnlyList<HomepageSectionType> EditableSections =
    [
        HomepageSectionType.Slider,
        HomepageSectionType.FeaturedProducts,
        HomepageSectionType.Promotions,
        HomepageSectionType.NewArrivals,
    ];

    /// <summary>
    /// The page of a shop that never saved its home page: the automatic page of D23 (banner, newest products,
    /// promotions). "Produits vedettes" is listed but stays empty until products are picked.
    /// </summary>
    public static readonly IReadOnlyList<(HomepageSectionType Type, bool IsVisible)> DefaultLayout =
    [
        (HomepageSectionType.Slider, true),
        (HomepageSectionType.FeaturedProducts, true),
        (HomepageSectionType.NewArrivals, true),
        (HomepageSectionType.Promotions, true),
    ];
}
