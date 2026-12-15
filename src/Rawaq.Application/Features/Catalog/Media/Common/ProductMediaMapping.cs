using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Features.Catalog.Media.Common;

internal static class ProductMediaMapping
{
    /// <summary>The row as <see cref="MediaResponse"/>; <paramref name="productColors"/> are the product's current colour codes (R14).</summary>
    public static MediaResponse ToResponse(this ProductMedia m, IReadOnlyCollection<string> productColors, string? uploadedByName) => new(
        m.Id, m.Kind, m.Color, m.IsCover, m.SortOrder, m.AltAr, m.AltEn, m.TintMaterial, m.OriginalName, m.Size, m.Width, m.Height, m.Triangles, m.TextureCount,
        m.Color is null || productColors.Contains(m.Color, StringComparer.Ordinal), m.CreatedAt, uploadedByName, m.Version);
}
