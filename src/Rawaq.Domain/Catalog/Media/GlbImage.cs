namespace Rawaq.Domain.Catalog.Media;

/// <summary>
/// R9: one texture embedded in a GLB. <see cref="Offset"/> and <see cref="Length"/> point inside the whole GLB byte array,
/// so the caller can probe the image header (its size is checked against <see cref="ProductMediaLimits.MaxTextureSide"/>).
/// </summary>
public sealed record GlbImage(string MimeType, int Offset, int Length);
