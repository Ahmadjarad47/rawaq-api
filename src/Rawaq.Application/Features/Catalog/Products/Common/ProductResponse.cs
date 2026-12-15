using Rawaq.Application.Features.Catalog.Media.Common;

namespace Rawaq.Application.Features.Catalog.Products.Common;

/// <summary>
/// One product with its colour codes (in display order), for the detail screen and after a save. <c>media</c> has all its live photos and the model with the public URLs, the same
/// shape as the public read (part 28; the URLs give 404 while the product is inactive, the dashboard then reads the files by <c>/products/{id}/media/{mediaId}/{variant}</c>).
/// </summary>
public sealed record ProductResponse(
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
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    uint Version,
    MediaDetail Media);
