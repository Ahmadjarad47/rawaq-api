using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Products.Common;

internal static class ProductMapping
{
    /// <summary>Needs the colours loaded; <paramref name="media"/> is every live media row of the product (part 28).</summary>
    public static ProductResponse ToResponse(this Product p, MediaDetail media) => new(
        p.Id, p.Slug, p.Type, p.Family, p.Name, p.NameEn, p.Width, p.Height, p.Price, p.Active, p.ColorCodes, p.Description,
        p.CreatedAt, p.UpdatedAt, p.Version, media);
}
