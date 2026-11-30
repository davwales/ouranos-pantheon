using Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Images.UploadImage;

public sealed class ImageSignatureTests
{
    public static TheoryData<byte[], string> KnownFormats =>
        new()
        {
            { [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00], "image/png" },
            { [0xFF, 0xD8, 0xFF, 0xE0, 0x00], "image/jpeg" },
            { [.. "RIFF"u8, 0x24, 0x00, 0x00, 0x00, .. "WEBPVP8 "u8], "image/webp" },
        };

    public static TheoryData<byte[]> UnknownFormats =>
        new()
        {
            { [] },
            { [.. "GIF89a"u8] },
            { [.. "RIFF"u8, 0x24, 0x00, 0x00, 0x00, .. "WAVEfmt "u8] },
            { [.. "RIFF"u8, 0x24, 0x00] },
        };

    [Theory]
    [MemberData(nameof(KnownFormats))]
    public void MediaTypeOf_WhenFormatIsSupported_ShouldReturnItsMediaType(
        byte[] content,
        string expected
    )
    {
        // Act
        var mediaType = ImageSignature.MediaTypeOf(content);

        // Assert
        mediaType.ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(UnknownFormats))]
    public void MediaTypeOf_WhenFormatIsNotSupported_ShouldReturnNull(byte[] content)
    {
        // Act
        var mediaType = ImageSignature.MediaTypeOf(content);

        // Assert
        mediaType.ShouldBeNull();
    }
}
