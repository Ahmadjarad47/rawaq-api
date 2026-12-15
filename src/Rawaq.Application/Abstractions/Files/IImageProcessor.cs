namespace Rawaq.Application.Abstractions.Files;

/// <summary>The image library behind the attachments and the catalogue photos (SkiaSharp, MIT): decode, turn upright from EXIF, scale down, re-encode, make the thumbnail or the variants.</summary>
public interface IImageProcessor
{
    /// <summary>The processed image, or null when the bytes do not decode or the image is above the pixel limit (<c>Attachment.Unreadable</c>).</summary>
    ProcessedImage? Process(byte[] content, ImageProfile profile);

    /// <summary>The catalogue variants of a product photo (spec 28 R5), or null when the bytes do not decode or the image is above the pixel limit. A small image is never scaled up.</summary>
    CatalogPhoto? ProcessCatalogPhoto(byte[] content);

    /// <summary>The size the image header declares, read without decoding the pixels, or null when no codec recognises the bytes.</summary>
    ImageSize? Probe(ReadOnlySpan<byte> content);
}
