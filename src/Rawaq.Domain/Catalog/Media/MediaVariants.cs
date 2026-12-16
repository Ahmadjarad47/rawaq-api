namespace Rawaq.Domain.Catalog.Media;

/// <summary>The file names and content types of the variants. The content type comes from the variant name, never from the store or the row (spec 28 section 2.3).</summary>
public static class MediaVariants
{
    public const string Webp = "image/webp";
    public const string Jpeg = "image/jpeg";
    public const string Glb = "model/gltf-binary";

    private static readonly MediaVariant[] PhotoVariants = [MediaVariant.W480, MediaVariant.W960, MediaVariant.W1600, MediaVariant.Jpg1600];
    private static readonly MediaVariant[] ModelVariants = [MediaVariant.Model];

    /// <summary>The last part of the storage key and of the URL: <c>480.webp</c>, <c>960.webp</c>, <c>1600.webp</c>, <c>1600.jpg</c> or <c>model.glb</c>.</summary>
    public static string FileName(MediaVariant variant) => variant switch
    {
        MediaVariant.W480 => "480.webp",
        MediaVariant.W960 => "960.webp",
        MediaVariant.W1600 => "1600.webp",
        MediaVariant.Jpg1600 => "1600.jpg",
        MediaVariant.Model => "model.glb",
        _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, "Unknown media variant."),
    };

    /// <summary>The variant of an exact (lower-case) file name, or null for any other text.</summary>
    public static MediaVariant? Parse(string? fileName) => fileName switch
    {
        "480.webp" => MediaVariant.W480,
        "960.webp" => MediaVariant.W960,
        "1600.webp" => MediaVariant.W1600,
        "1600.jpg" => MediaVariant.Jpg1600,
        "model.glb" => MediaVariant.Model,
        _ => null,
    };

    /// <summary>The <c>Content-Type</c> a variant is served with. It is a security header, so an unknown value throws instead of falling back to a type.</summary>
    public static string ContentType(MediaVariant variant) => variant switch
    {
        MediaVariant.W480 => Webp,
        MediaVariant.W960 => Webp,
        MediaVariant.W1600 => Webp,
        MediaVariant.Jpg1600 => Jpeg,
        MediaVariant.Model => Glb,
        _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, "Unknown media variant."),
    };

    /// <summary>The variants a kind stores; a variant outside this list does not belong to a row of that kind.</summary>
    public static IReadOnlyList<MediaVariant> For(MediaKind kind) => kind switch
    {
        MediaKind.Photo => PhotoVariants,
        MediaKind.Model => ModelVariants,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown media kind."),
    };
}
