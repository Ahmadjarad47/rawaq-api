using Rawaq.Application.Features.Catalog.Media.Common;

namespace Rawaq.Application.Features.Catalog.Products.Common;

/// <summary>
/// A product row of the admin list. <c>hasBom</c> and <c>hasCostProfile</c> say whether the product has its BOM and cost profile; <c>media</c> is the summary of all its live media with
/// the public URLs (part 28; they give 404 while the product is inactive).
/// </summary>
public sealed record ProductListItem(
    Guid Id,
    string Slug,
    string Type,
    string Family,
    string Name,
    string NameEn,
    int Width,
    int Height,
    decimal Price,
    bool Active,
    IReadOnlyList<string> Colors,
    string? Description,
    bool HasBom,
    bool HasCostProfile,
    uint Version,
    MediaSummary Media);
