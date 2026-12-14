namespace Rawaq.Application.Abstractions.Files;

/// <summary>
/// An image after <see cref="IImageProcessor.Process"/>: the bytes to store (re-encoded, so no EXIF or GPS is left), their type and size in pixels, the JPEG thumbnail (at most 320 px)
/// and, for a signature, the share of the pixels that are ink (0 to 1).
/// </summary>
public sealed record ProcessedImage(byte[] Content, string ContentType, int Width, int Height, byte[] Thumbnail, double Ink);
