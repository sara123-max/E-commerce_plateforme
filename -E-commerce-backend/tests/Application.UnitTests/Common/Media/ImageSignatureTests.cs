using CleanArchitecture.Application.Features.Catalogue.Images;

namespace CleanArchitecture.Application.UnitTests.Common.Media;

/// <summary>JPG and PNG are recognised from their first bytes, whatever the file is called.</summary>
public class ImageSignatureTests
{
    [Test]
    public void Jpg_and_png_are_recognised()
    {
        ImageSignature.Detect([0xFF, 0xD8, 0xFF, 0xE0, 0x00]).ShouldBe("image/jpeg");
        ImageSignature.Detect([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00]).ShouldBe("image/png");
    }

    [Test]
    public void Other_files_are_not_recognised()
    {
        ImageSignature.Detect("GIF89a"u8).ShouldBeNull();
        ImageSignature.Detect("RIFF\0\0\0\0WEBP"u8).ShouldBeNull();
        ImageSignature.Detect("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8).ShouldBeNull();
        ImageSignature.Detect("%PDF-1.7"u8).ShouldBeNull();
        ImageSignature.Detect([0xFF, 0xD8]).ShouldBeNull(); // too short
        ImageSignature.Detect([]).ShouldBeNull();
    }
}
