namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Checks and prepares an uploaded image (US-018, D20): decodes it (JPG or PNG only), turns phone photos
/// the right way up, reduces it to fit in <see cref="ImageProcessingOptions.MaxDimension"/>, makes a thumbnail,
/// and re-encodes both. Re-encoding also drops the photo's hidden metadata (GPS position, camera…).
/// </summary>
public interface IImageProcessor
{
    ImageProcessingResult Process(byte[] content, ImageProcessingOptions options);
}

/// <param name="MaxDimension">Largest width or height of the stored image, in pixels.</param>
/// <param name="ThumbnailMaxDimension">Largest width or height of the thumbnail, in pixels.</param>
/// <param name="MaxPixels">Refuses images whose decoded size would be larger (protection against "image bombs").</param>
public sealed record ImageProcessingOptions(int MaxDimension, int ThumbnailMaxDimension, long MaxPixels);

public enum ImageProcessingError
{
    None = 0,
    /// <summary>Not a readable JPG or PNG (wrong format, damaged or truncated file).</summary>
    NotAnImage = 1,
    /// <summary>Width × height above <see cref="ImageProcessingOptions.MaxPixels"/>.</summary>
    TooManyPixels = 2,
}

/// <param name="ContentType">"image/jpeg" or "image/png" (a PNG stays a PNG, to keep transparency).</param>
/// <param name="Extension">".jpg" or ".png".</param>
public sealed record ProcessedImage(
    string ContentType,
    string Extension,
    byte[] Content,
    int Width,
    int Height,
    byte[] Thumbnail);

public sealed record ImageProcessingResult(ProcessedImage? Image, ImageProcessingError Error)
{
    public static ImageProcessingResult Success(ProcessedImage image) => new(image, ImageProcessingError.None);

    public static ImageProcessingResult Failed(ImageProcessingError error) => new(null, error);
}
