namespace Rawaq.Domain.Catalog.Media;

/// <summary>
/// What <see cref="ProductMedia.Create"/> needs: the id (chosen before the files are written, since the storage keys carry it), the product, the kind, the editable fields, and what the
/// processing (R5) or the GLB check (R9) found: the hash of the main stored file, the total stored size, the photo's size in pixels or the model's triangles and textures.
/// </summary>
public sealed record ProductMediaDraft(
    Guid Id,
    Guid ProductId,
    MediaKind Kind,
    string? Color,
    bool IsCover,
    short SortOrder,
    string? AltAr,
    string? AltEn,
    string? TintMaterial,
    string Hash,
    string OriginalName,
    long Size,
    int? Width,
    int? Height,
    int? Triangles,
    int? TextureCount);
