using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// An image uploaded for the home page slider (US-072, D55). Like product images, the file is in the file storage
/// and this row keeps its keys. An image can be uploaded before the page is saved (to preview it): one that no saved
/// slide uses is deleted after a day, or as soon as the slide that used it is removed.
/// </summary>
public class HomepageImage : BaseTenantEntity
{
    public const int StorageKeyMaxLength = 300;
    public const int FileNameMaxLength = 255;

    // Required by EF Core.
    private HomepageImage()
    {
    }

    /// <summary>Key of the resized image in the file storage ("stores/12/homepage/7f3c….jpg").</summary>
    public string StorageKey { get; private set; } = string.Empty;

    /// <summary>Key of the small copy shown in the editor.</summary>
    public string ThumbnailKey { get; private set; } = string.Empty;

    /// <summary>"image/jpeg" or "image/png".</summary>
    public string ContentType { get; private set; } = string.Empty;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public long SizeBytes { get; private set; }

    /// <summary>Name of the uploaded file, for display only (never used to build a path).</summary>
    public string OriginalFileName { get; private set; } = string.Empty;

    /// <summary>
    /// The product photo this image was copied from (collage, D55), so picking the same photo again reuses the copy.
    /// Not a foreign key: the copy stays valid when the product or its photo is deleted.
    /// </summary>
    public int? SourceProductImageId { get; private set; }

    public static HomepageImage Create(
        string storageKey, string thumbnailKey, string contentType, int width, int height, long sizeBytes, string? originalFileName) =>
        Build(storageKey, thumbnailKey, contentType, width, height, sizeBytes, originalFileName, sourceProductImageId: null);

    /// <summary>A copy of a product photo of the shop, for the slider.</summary>
    public static HomepageImage CopyOfProductPhoto(
        int productImageId, string storageKey, string thumbnailKey, string contentType, int width, int height, long sizeBytes,
        string? originalFileName) =>
        Build(storageKey, thumbnailKey, contentType, width, height, sizeBytes, originalFileName, productImageId);

    private static HomepageImage Build(
        string storageKey, string thumbnailKey, string contentType, int width, int height, long sizeBytes,
        string? originalFileName, int? sourceProductImageId)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || string.IsNullOrWhiteSpace(thumbnailKey))
        {
            throw new DomainException("L'image n'a pas été enregistrée.");
        }

        var name = string.IsNullOrWhiteSpace(originalFileName) ? "image" : Path.GetFileName(originalFileName.Trim());

        return new HomepageImage
        {
            SourceProductImageId = sourceProductImageId,
            StorageKey = storageKey,
            ThumbnailKey = thumbnailKey,
            ContentType = contentType,
            Width = width,
            Height = height,
            SizeBytes = sizeBytes,
            OriginalFileName = name.Length > FileNameMaxLength ? name[..FileNameMaxLength] : name,
        };
    }
}
