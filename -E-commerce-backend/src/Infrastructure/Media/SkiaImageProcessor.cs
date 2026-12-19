using CleanArchitecture.Application.Common.Interfaces;
using SkiaSharp;

namespace CleanArchitecture.Infrastructure.Media;

/// <summary>
/// Image preparation with SkiaSharp (D20). Steps: read the header (format and size, before decoding anything),
/// decode — directly at a reduced size for big JPG photos, which saves memory —, apply the photo's orientation
/// (phones store many photos sideways with an "orientation" tag), reduce to the maximum size, make the
/// thumbnail, and encode again (JPG quality 85, PNG lossless). The new files contain no metadata.
/// </summary>
public sealed class SkiaImageProcessor : IImageProcessor
{
    private const int JpegQuality = 85;

    public ImageProcessingResult Process(byte[] content, ImageProcessingOptions options)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(options);

        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png))
        {
            return ImageProcessingResult.Failed(ImageProcessingError.NotAnImage);
        }

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0)
        {
            return ImageProcessingResult.Failed(ImageProcessingError.NotAnImage);
        }

        if ((long)info.Width * info.Height > options.MaxPixels)
        {
            return ImageProcessingResult.Failed(ImageProcessingError.TooManyPixels);
        }

        var bitmap = Decode(codec, options.MaxDimension);
        if (bitmap is null)
        {
            return ImageProcessingResult.Failed(ImageProcessingError.NotAnImage);
        }

        try
        {
            bitmap = Replace(bitmap, Orient(bitmap, codec.EncodedOrigin));
            bitmap = Replace(bitmap, FitWithin(bitmap, options.MaxDimension));

            using var thumbnail = FitWithin(bitmap, options.ThumbnailMaxDimension);

            var isPng = codec.EncodedFormat == SKEncodedImageFormat.Png;
            var format = isPng ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg;

            return ImageProcessingResult.Success(new ProcessedImage(
                isPng ? "image/png" : "image/jpeg",
                isPng ? ".png" : ".jpg",
                Encode(bitmap, format),
                bitmap.Width,
                bitmap.Height,
                Encode(thumbnail ?? bitmap, format)));
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    /// <summary>Decodes into sRGB colours; a big JPG is decoded directly at 1/2, 1/4… of its size when possible.</summary>
    private static SKBitmap? Decode(SKCodec codec, int maxDimension)
    {
        var info = codec.Info;
        var largest = Math.Max(info.Width, info.Height);
        var size = new SKSizeI(info.Width, info.Height);

        if (largest > maxDimension)
        {
            // A JPG can be decoded at 1/8, 2/8 … 8/8 of its size, and the codec rounds DOWN to those steps:
            // the wanted scale is rounded UP to the next eighth so the result is never smaller than wanted.
            var scale = MathF.Ceiling((float)maxDimension / largest * 8f) / 8f;
            var scaled = codec.GetScaledDimensions(Math.Min(1f, scale));
            if (Math.Max(scaled.Width, scaled.Height) >= maxDimension)
            {
                size = scaled;
            }
        }

        var target = new SKImageInfo(
            size.Width,
            size.Height,
            SKImageInfo.PlatformColorType,
            info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul,
            SKColorSpace.CreateSrgb());

        var bitmap = new SKBitmap(target);
        if (codec.GetPixels(target, bitmap.GetPixels()) != SKCodecResult.Success)
        {
            // Damaged or truncated file.
            bitmap.Dispose();
            return null;
        }

        return bitmap;
    }

    /// <summary>Applies the EXIF orientation so the picture is stored the right way up. Null when nothing to do.</summary>
    private static SKBitmap? Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
        {
            return null;
        }

        var swapsSides = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var width = swapsSides ? source.Height : source.Width;
        var height = swapsSides ? source.Width : source.Height;

        var result = new SKBitmap(new SKImageInfo(width, height, source.ColorType, source.AlphaType, source.ColorSpace));
        using (var canvas = new SKCanvas(result))
        {
            canvas.Clear(SKColors.Transparent);

            switch (origin)
            {
                case SKEncodedOrigin.TopRight: // mirrored horizontally
                    canvas.Translate(width, 0);
                    canvas.Scale(-1, 1);
                    break;
                case SKEncodedOrigin.BottomRight: // rotated 180°
                    canvas.Translate(width, height);
                    canvas.RotateDegrees(180);
                    break;
                case SKEncodedOrigin.BottomLeft: // mirrored vertically
                    canvas.Translate(0, height);
                    canvas.Scale(1, -1);
                    break;
                case SKEncodedOrigin.LeftTop: // transposed
                    canvas.Scale(-1, 1);
                    canvas.RotateDegrees(90);
                    break;
                case SKEncodedOrigin.RightTop: // must turn 90° clockwise
                    canvas.Translate(width, 0);
                    canvas.RotateDegrees(90);
                    break;
                case SKEncodedOrigin.RightBottom: // transverse
                    canvas.Translate(width, height);
                    canvas.Scale(1, -1);
                    canvas.RotateDegrees(90);
                    break;
                case SKEncodedOrigin.LeftBottom: // must turn 90° counter-clockwise
                    canvas.Translate(0, height);
                    canvas.RotateDegrees(270);
                    break;
            }

            // A quarter turn or a mirror moves whole pixels: "nearest" copies them exactly, without blur.
            using var image = SKImage.FromBitmap(source);
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None), null);
            canvas.Flush();
        }

        return result;
    }

    /// <summary>
    /// A copy reduced to fit in a <paramref name="maxDimension"/> square (proportions kept), or null when the
    /// image is already small enough (images are never enlarged).
    /// </summary>
    private static SKBitmap? FitWithin(SKBitmap source, int maxDimension)
    {
        var largest = Math.Max(source.Width, source.Height);
        if (largest <= maxDimension)
        {
            return null;
        }

        var ratio = (double)maxDimension / largest;
        var width = Math.Max(1, (int)Math.Round(source.Width * ratio));
        var height = Math.Max(1, (int)Math.Round(source.Height * ratio));

        // Halve first while the image is more than twice too big (each half averages 2×2 pixels), then one
        // high-quality step: a single big step would skip pixels and make edges look jagged.
        var current = source;
        try
        {
            while (current.Width >= width * 2 && current.Height >= height * 2)
            {
                var half = Resize(current, current.Width / 2, current.Height / 2, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
                if (!ReferenceEquals(current, source))
                {
                    current.Dispose();
                }

                current = half;
            }

            return Resize(current, width, height, new SKSamplingOptions(SKCubicResampler.Mitchell));
        }
        finally
        {
            if (!ReferenceEquals(current, source))
            {
                current.Dispose();
            }
        }
    }

    private static SKBitmap Resize(SKBitmap source, int width, int height, SKSamplingOptions sampling) =>
        source.Resize(new SKImageInfo(width, height, source.ColorType, source.AlphaType, source.ColorSpace), sampling)
        ?? throw new InvalidOperationException("The image could not be resized.");

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(format, format == SKEncodedImageFormat.Jpeg ? JpegQuality : 100)
                            ?? throw new InvalidOperationException("The image could not be encoded.");
        return encoded.ToArray();
    }

    /// <summary>Keeps <paramref name="next"/> (disposing <paramref name="current"/>) when there is one.</summary>
    private static SKBitmap Replace(SKBitmap current, SKBitmap? next)
    {
        if (next is null)
        {
            return current;
        }

        current.Dispose();
        return next;
    }
}
