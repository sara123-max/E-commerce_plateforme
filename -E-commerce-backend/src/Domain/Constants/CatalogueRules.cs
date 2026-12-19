namespace CleanArchitecture.Domain.Constants;

/// <summary>Limits of the catalogue (Phase 3, decision D20).</summary>
public static class CatalogueRules
{
    /// <summary>"Sous-catégories illimitées en profondeur raisonnable" (US-014): at most 5 levels.</summary>
    public const int MaxCategoryDepth = 5;

    /// <summary>Gallery size per product (US-018).</summary>
    public const int MaxImagesPerProduct = 10;

    /// <summary>Largest accepted upload: 5 MB (JPG or PNG only, US-018).</summary>
    public const long MaxImageBytes = 5 * 1024 * 1024;

    /// <summary>
    /// Largest decoded image accepted (width × height): 40 megapixels. A small file can hide a huge picture
    /// ("image bomb") that would fill the server's memory once decoded.
    /// </summary>
    public const long MaxImagePixels = 40_000_000;

    /// <summary>Uploaded images are reduced to fit in this square (pixels).</summary>
    public const int ImageMaxDimension = 1600;

    /// <summary>Thumbnail used in lists (pixels).</summary>
    public const int ThumbnailMaxDimension = 400;

    /// <summary>Default low-stock alert threshold of a new product (US-017).</summary>
    public const int DefaultLowStockThreshold = 5;
}
