using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// An image of a product's gallery (US-018). The file itself is in the file storage (never in the
/// database); this row keeps its storage keys and metadata. One primary image per product at most.
/// </summary>
public class ProductImage : BaseTenantEntity
{
    public const int StorageKeyMaxLength = 300;
    public const int FileNameMaxLength = 255;

    // Required by EF Core.
    private ProductImage()
    {
    }

    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;

    /// <summary>Key of the resized image in the file storage (e.g. "12/products/40/7f3c….jpg").</summary>
    public string StorageKey { get; private set; } = string.Empty;
    /// <summary>Key of the thumbnail used in lists.</summary>
    public string ThumbnailKey { get; private set; } = string.Empty;

    /// <summary>"image/jpeg" or "image/png".</summary>
    public string ContentType { get; private set; } = string.Empty;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public long SizeBytes { get; private set; }
    /// <summary>Name of the uploaded file, for display only (never used to build a path).</summary>
    public string OriginalFileName { get; private set; } = string.Empty;

    public bool IsPrimary { get; private set; }
    public int SortOrder { get; private set; }

    public static ProductImage Create(
        Product product, string storageKey, string thumbnailKey, string contentType,
        int width, int height, long sizeBytes, string originalFileName, int sortOrder)
    {
        ArgumentNullException.ThrowIfNull(product);

        if (string.IsNullOrWhiteSpace(storageKey) || string.IsNullOrWhiteSpace(thumbnailKey))
        {
            throw new DomainException("L'image n'a pas été enregistrée.");
        }

        var name = string.IsNullOrWhiteSpace(originalFileName) ? "image" : Path.GetFileName(originalFileName.Trim());

        return new ProductImage
        {
            Product = product,
            ProductId = product.Id,
            StorageKey = storageKey,
            ThumbnailKey = thumbnailKey,
            ContentType = contentType,
            Width = width,
            Height = height,
            SizeBytes = sizeBytes,
            OriginalFileName = name.Length > FileNameMaxLength ? name[..FileNameMaxLength] : name,
            SortOrder = sortOrder,
        };
    }

    /// <summary>Position in the gallery (0 = first).</summary>
    public void MoveTo(int sortOrder)
    {
        if (sortOrder < 0)
        {
            throw new DomainException("La position de l'image ne peut pas être négative.");
        }

        SortOrder = sortOrder;
    }

    public void MarkPrimary() => IsPrimary = true;

    public void UnmarkPrimary() => IsPrimary = false;
}
