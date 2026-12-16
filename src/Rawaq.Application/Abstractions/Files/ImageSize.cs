namespace Rawaq.Application.Abstractions.Files;

/// <summary>The size in pixels an image header declares (before the EXIF origin is applied), from <see cref="IImageProcessor.Probe"/>.</summary>
public sealed record ImageSize(int Width, int Height);
