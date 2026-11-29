using System.Net.Mime;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage;

internal static class ImageSignature
{
    /// <summary>
    /// The media type of a PNG, JPEG or WebP file read from its leading bytes, or null for
    /// anything else. These are the formats OuranosMl accepts as an image to edit.
    /// </summary>
    public static string? MediaTypeOf(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return MediaTypeNames.Image.Png;
        }

        if (content.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
        {
            return MediaTypeNames.Image.Jpeg;
        }

        if (
            content.Length >= 12
            && content.StartsWith("RIFF"u8)
            && content[8..12].SequenceEqual("WEBP"u8)
        )
        {
            return MediaTypeNames.Image.Webp;
        }

        return null;
    }
}
