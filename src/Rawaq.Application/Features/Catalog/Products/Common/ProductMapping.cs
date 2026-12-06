using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Products.Common;

internal static class ProductMapping
{
    /// <summary>Needs the colours loaded.</summary>
    public static ProductResponse ToResponse(this Product p) => new(
        p.Id, p.Slug, p.Type, p.Family, p.Name, p.NameEn, p.Width, p.Height, p.Price, p.Active, p.ColorCodes, p.Description,
        p.CreatedAt, p.UpdatedAt, p.Version);
}
