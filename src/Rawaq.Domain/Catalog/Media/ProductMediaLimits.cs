namespace Rawaq.Domain.Catalog.Media;

/// <summary>The fixed limits of spec 28 (R3, R4, R5, R9, R16, R17; decision 4).</summary>
public static class ProductMediaLimits
{
    /// <summary>R4: live photos per product.</summary>
    public const int MaxPhotos = 12;

    /// <summary>R4: live models per product (a new one replaces the old one).</summary>
    public const int MaxModels = 1;

    /// <summary>R3.</summary>
    public const long MaxPhotoBytes = 15L * 1024 * 1024;

    /// <summary>R3.</summary>
    public const long MaxModelBytes = 25L * 1024 * 1024;

    /// <summary>R5: the longest side of an uploaded photo must be at least this.</summary>
    public const int MinPhotoSide = 800;

    /// <summary>R5: a decoded photo above this many pixels is refused (a decompression bomb).</summary>
    public const long MaxPixels = 60_000_000;

    /// <summary>R9.</summary>
    public const int MaxTriangles = 500_000;

    /// <summary>R9.</summary>
    public const int MaxNodes = 5_000;

    /// <summary>R9.</summary>
    public const int MaxMaterials = 64;

    /// <summary>R9: the longest side of a texture inside a GLB.</summary>
    public const int MaxTextureSide = 4096;

    /// <summary>R5: WebP quality of the photo variants.</summary>
    public const int WebpQuality = 82;

    /// <summary>R5: JPEG quality of the fallback variant (on white).</summary>
    public const int JpegQuality = 85;

    /// <summary>R17: the request size limit of the upload endpoint (nginx allows 27m on the same path).</summary>
    public const long MaxRequestBytes = 26L * 1024 * 1024;

    /// <summary>Section 2.1: <c>sort_order</c> is 0..99.</summary>
    public const short MaxSortOrder = 99;

    /// <summary>Section 2.1: each alt text.</summary>
    public const int AltMax = 150;

    /// <summary>Section 2.1: the tint material name.</summary>
    public const int TintMax = 64;

    /// <summary>Section 2.1: the original name after cleaning.</summary>
    public const int OriginalNameMax = 200;

    /// <summary>R16: a soft-deleted row and its files go after this many days.</summary>
    public const int PurgeAfterDays = 30;

    /// <summary>R16: a key under <c>catalog/</c> with no row is swept once it is older than this.</summary>
    public const int OrphanAfterHours = 24;

    /// <summary>R16: the most rows or keys one sweep removes.</summary>
    public const int MaxPerSweep = 500;

    /// <summary>R3: the largest file a kind accepts.</summary>
    public static long MaxBytesFor(MediaKind kind) => kind == MediaKind.Model ? MaxModelBytes : MaxPhotoBytes;

    /// <summary>R4: the live rows of one kind a product may have.</summary>
    public static int MaxCountFor(MediaKind kind) => kind == MediaKind.Model ? MaxModels : MaxPhotos;
}
