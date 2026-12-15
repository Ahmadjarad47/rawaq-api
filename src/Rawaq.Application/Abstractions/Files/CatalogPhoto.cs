namespace Rawaq.Application.Abstractions.Files;

/// <summary>
/// A catalogue photo after <see cref="IImageProcessor.ProcessCatalogPhoto"/> (spec 28 R5): the four variants in <c>MediaVariants.For(Photo)</c> order (WebP 480, 960, 1600 and the JPEG 1600),
/// upright, on white and without EXIF. <see cref="Width"/> and <see cref="Height"/> are the size of the 1600 variants.
/// </summary>
public sealed record CatalogPhoto(int Width, int Height, IReadOnlyList<CatalogVariant> Variants);
