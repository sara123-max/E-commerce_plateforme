using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Features.Catalogue.Images;

/// <summary>An image of a product's gallery, with the addresses the browser loads.</summary>
public sealed record ProductImageDto(
    int Id,
    string Url,
    string ThumbnailUrl,
    int Width,
    int Height,
    long SizeBytes,
    string FileName,
    bool IsPrimary,
    int SortOrder);

/// <summary>The French messages of the image upload, shared by the validator and the endpoint.</summary>
public static class ProductImageMessages
{
    public const string Missing = "Choisissez une image JPG ou PNG.";
    public const string TooLarge = "L'image dépasse 5 Mo (taille maximale).";
    public const string WrongFormat = "Format non accepté : JPG ou PNG uniquement.";
    public const string NotAnImage = "Ce fichier n'est pas une image JPG ou PNG valide.";
    public const string TooManyPixels = "L'image est trop grande en pixels (40 mégapixels maximum).";
}

/// <summary>
/// Recognises a JPG or a PNG from its first bytes ("magic bytes"). The file name and the Content-Type sent
/// by the browser are NOT trusted: they are chosen by whoever sends the file.
/// </summary>
public static class ImageSignature
{
    // "new byte[]" returned as a ReadOnlySpan is compiled to static data: no allocation per call.
    private static ReadOnlySpan<byte> Png => new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>"image/jpeg", "image/png", or null for anything else.</summary>
    public static string? Detect(ReadOnlySpan<byte> content)
    {
        if (content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
        {
            return "image/jpeg";
        }

        if (content.Length >= Png.Length && content[..Png.Length].SequenceEqual(Png))
        {
            return "image/png";
        }

        return null;
    }
}

internal static class ProductImageRules
{
    public static ResourceNotFoundException NotFound() => new("Cette image est introuvable.");

    /// <summary>
    /// Storage keys of a new image. Built only from server-side values (shop, product, random id): the
    /// uploaded file's name never becomes part of a path.
    /// </summary>
    public static (string Image, string Thumbnail) NewKeys(int storeId, int productId, string extension)
    {
        var id = Guid.NewGuid().ToString("N");
        var folder = $"stores/{storeId}/products/{productId}";
        return ($"{folder}/{id}{extension}", $"{folder}/{id}_thumb{extension}");
    }

    public static ProductImageDto ToDto(ProductImage image, IFileStorage storage) => new(
        image.Id,
        storage.GetPublicUrl(image.StorageKey),
        storage.GetPublicUrl(image.ThumbnailKey),
        image.Width,
        image.Height,
        image.SizeBytes,
        image.OriginalFileName,
        image.IsPrimary,
        image.SortOrder);

    public static IReadOnlyList<ProductImageDto> ToDtos(IEnumerable<ProductImage> images, IFileStorage storage) =>
        [.. images.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => ToDto(i, storage))];

    /// <summary>
    /// Removes files once the database no longer points to them. A failure is only logged: the row is already
    /// gone, so the shop is not affected (at worst an unused file stays on disk).
    /// </summary>
    public static async Task DeleteFilesQuietlyAsync(IFileStorage storage, ILogger logger, IEnumerable<string> keys)
    {
        foreach (var key in keys)
        {
            try
            {
                await storage.DeleteAsync(key, CancellationToken.None);
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Image file {StorageKey} could not be deleted.", key);
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Image file {StorageKey} could not be deleted.", key);
            }
        }
    }
}
