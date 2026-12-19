using SkiaSharp;

namespace CleanArchitecture.Web.IntegrationTests.Media;

/// <summary>Real JPG/PNG files made in memory for the image tests.</summary>
internal static class TestImages
{
    public static byte[] Jpeg(int width, int height) => Draw(width, height, SKEncodedImageFormat.Jpeg);

    public static byte[] Png(int width, int height) => Draw(width, height, SKEncodedImageFormat.Png);

    /// <summary>
    /// Adds an EXIF "orientation" tag, like a phone that stores a photo sideways
    /// (6 = the picture must be turned 90° clockwise to be seen the right way up).
    /// </summary>
    public static byte[] WithExifOrientation(byte[] jpeg, ushort orientation)
    {
        byte[] payload =
        [
            .."Exif\0\0"u8,
            .."MM"u8, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08, // TIFF header (big-endian), first IFD at offset 8
            0x00, 0x01,                                  // 1 entry
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, // tag 0x0112 Orientation, SHORT, count 1
            (byte)(orientation >> 8), (byte)orientation, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,                      // no next IFD
        ];
        var length = payload.Length + 2;
        byte[] segment = [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. payload];

        // Right after the "start of image" marker (FF D8).
        return [.. jpeg.AsSpan(0, 2), .. segment, .. jpeg.AsSpan(2)];
    }

    public static (int Width, int Height) SizeOf(byte[] content)
    {
        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data) ?? throw new InvalidOperationException("Not an image.");
        return (codec.Info.Width, codec.Info.Height);
    }

    public static SKColor PixelAt(byte[] content, int x, int y)
    {
        using var bitmap = SKBitmap.Decode(content) ?? throw new InvalidOperationException("Not an image.");
        return bitmap.GetPixel(x, y);
    }

    /// <summary>JPG is lossy: colours are compared with a tolerance.</summary>
    public static bool Looks(SKColor actual, SKColor expected) =>
        Math.Abs(actual.Red - expected.Red) < 60
        && Math.Abs(actual.Green - expected.Green) < 60
        && Math.Abs(actual.Blue - expected.Blue) < 60;

    /// <summary>Four coloured quarters: top-left red, top-right blue, bottom-left green, bottom-right white.</summary>
    private static byte[] Draw(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint())
        {
            float halfWidth = width / 2f, halfHeight = height / 2f;

            paint.Color = SKColors.Red;
            canvas.DrawRect(SKRect.Create(0, 0, halfWidth, halfHeight), paint);
            paint.Color = SKColors.Blue;
            canvas.DrawRect(SKRect.Create(halfWidth, 0, width - halfWidth, halfHeight), paint);
            paint.Color = SKColors.Lime;
            canvas.DrawRect(SKRect.Create(0, halfHeight, halfWidth, height - halfHeight), paint);
            paint.Color = SKColors.White;
            canvas.DrawRect(SKRect.Create(halfWidth, halfHeight, width - halfWidth, height - halfHeight), paint);
            canvas.Flush();
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }
}
