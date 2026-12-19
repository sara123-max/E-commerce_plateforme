using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Infrastructure.Media;
using SkiaSharp;

namespace CleanArchitecture.Web.IntegrationTests.Media;

/// <summary>Image preparation with SkiaSharp (US-018, D20) — no database, no HTTP.</summary>
public class SkiaImageProcessorTests
{
    private static readonly ImageProcessingOptions Options = new(MaxDimension: 1600, ThumbnailMaxDimension: 400, MaxPixels: 40_000_000);

    private readonly SkiaImageProcessor _processor = new();

    [Test]
    public void A_big_photo_is_reduced_to_1600_pixels_with_a_400_pixel_thumbnail()
    {
        var result = _processor.Process(TestImages.Jpeg(4000, 3000), Options);

        result.Error.ShouldBe(ImageProcessingError.None);
        var image = result.Image!;
        image.ContentType.ShouldBe("image/jpeg");
        image.Extension.ShouldBe(".jpg");
        (image.Width, image.Height).ShouldBe((1600, 1200));
        TestImages.SizeOf(image.Content).ShouldBe((1600, 1200));
        TestImages.SizeOf(image.Thumbnail).ShouldBe((400, 300));
    }

    [Test]
    public void A_png_stays_a_png_and_a_small_image_is_never_enlarged()
    {
        var image = _processor.Process(TestImages.Png(300, 200), Options).Image!;

        image.ContentType.ShouldBe("image/png");
        image.Extension.ShouldBe(".png");
        TestImages.SizeOf(image.Content).ShouldBe((300, 200));
        TestImages.SizeOf(image.Thumbnail).ShouldBe((300, 200));
    }

    [Test]
    public void A_sideways_phone_photo_is_turned_the_right_way_up()
    {
        // Stored 200×100 with orientation 6 ("turn 90° clockwise"): it must come out 100×200.
        var photo = TestImages.WithExifOrientation(TestImages.Jpeg(200, 100), orientation: 6);

        var image = _processor.Process(photo, Options).Image!;

        TestImages.SizeOf(image.Content).ShouldBe((100, 200));
        // Turned clockwise, the stored corners move: bottom-left → top-left, top-left → top-right, etc.
        TestImages.Looks(TestImages.PixelAt(image.Content, 20, 20), SKColors.Lime).ShouldBeTrue("top-left");
        TestImages.Looks(TestImages.PixelAt(image.Content, 80, 20), SKColors.Red).ShouldBeTrue("top-right");
        TestImages.Looks(TestImages.PixelAt(image.Content, 20, 180), SKColors.White).ShouldBeTrue("bottom-left");
        TestImages.Looks(TestImages.PixelAt(image.Content, 80, 180), SKColors.Blue).ShouldBeTrue("bottom-right");
    }

    [Test]
    public void The_saved_image_keeps_no_hidden_metadata()
    {
        var photo = TestImages.WithExifOrientation(TestImages.Jpeg(200, 100), orientation: 1);
        photo.AsSpan().IndexOf("Exif"u8).ShouldBeGreaterThan(0);

        var image = _processor.Process(photo, Options).Image!;

        image.Content.AsSpan().IndexOf("Exif"u8).ShouldBe(-1);
        image.Thumbnail.AsSpan().IndexOf("Exif"u8).ShouldBe(-1);
    }

    [Test]
    public void Files_that_are_not_readable_images_are_refused()
    {
        var jpeg = TestImages.Jpeg(400, 300);

        _processor.Process("Bonjour, ceci n'est pas une image."u8.ToArray(), Options).Error.ShouldBe(ImageProcessingError.NotAnImage);
        _processor.Process(jpeg[..(jpeg.Length / 2)], Options).Error.ShouldBe(ImageProcessingError.NotAnImage);
        _processor.Process(jpeg[..20], Options).Error.ShouldBe(ImageProcessingError.NotAnImage);
    }

    [Test]
    public void An_image_with_too_many_pixels_is_refused_before_being_decoded()
    {
        var result = _processor.Process(TestImages.Jpeg(200, 100), Options with { MaxPixels = 10_000 });

        result.Error.ShouldBe(ImageProcessingError.TooManyPixels);
        result.Image.ShouldBeNull();
    }
}
