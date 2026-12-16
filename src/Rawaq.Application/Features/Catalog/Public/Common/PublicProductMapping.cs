using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Public.Common;

internal static class PublicProductMapping
{
    /// <summary>Needs the colours loaded; <paramref name="media"/> is the public media of the product (R14).</summary>
    public static PublicProduct ToPublic(this Product p, MediaDetail media) => new(
        p.Id, p.Slug, p.Type, p.Family, p.Name, p.NameEn, p.Width, p.Height, p.Price, p.ColorCodes, p.Description, media);

    /// <summary>Needs the colours loaded; <paramref name="media"/> is the public media summary of the product (R14).</summary>
    public static PublicProductListItem ToPublicListItem(this Product p, MediaSummary media) => new(
        p.Id, p.Slug, p.Type, p.Family, p.Name, p.NameEn, p.Width, p.Height, p.Price, p.ColorCodes, p.Description, media);
}
