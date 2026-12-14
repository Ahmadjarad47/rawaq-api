namespace Rawaq.Application.Abstractions.Files;

/// <summary>The image library behind the attachments (SkiaSharp, MIT): decode, turn upright from EXIF, scale down, re-encode, make the thumbnail.</summary>
public interface IImageProcessor
{
    /// <summary>The processed image, or null when the bytes do not decode or the image is above the pixel limit (<c>Attachment.Unreadable</c>).</summary>
    ProcessedImage? Process(byte[] content, ImageProfile profile);
}
