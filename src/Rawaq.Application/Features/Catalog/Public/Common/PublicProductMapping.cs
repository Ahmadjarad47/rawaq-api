using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Public.Common;

internal static class PublicProductMapping
{
    /// <summary>Needs the colours loaded.</summary>
    public static PublicProduct ToPublic(this Product p) => new(
        p.Id, p.Slug, p.Type, p.Family, p.Name, p.NameEn, p.Width, p.Height, p.Price, p.ColorCodes, p.Description);
}
