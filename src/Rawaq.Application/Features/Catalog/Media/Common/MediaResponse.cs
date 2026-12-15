using Rawaq.Domain.Catalog.Media;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>
/// One photo or the model of a product as the dashboard reads it (spec 28 section 5). No storage key and no URL: the files are <c>GET /products/{id}/media/{mediaId}/{variant}</c>.
/// <see cref="ColorOnProduct"/> is false for a photo whose colour was taken off the product since (it is hidden from the public site, R14); true when there is no colour.
/// </summary>
public sealed record MediaResponse(
    Guid Id,
    MediaKind Kind,
    string? Color,
    bool IsCover,
    short SortOrder,
    string? AltAr,
    string? AltEn,
    string? TintMaterial,
    string OriginalName,
    long Size,
    int? Width,
    int? Height,
    int? Triangles,
    int? TextureCount,
    bool ColorOnProduct,
    DateTimeOffset CreatedAt,
    string? UploadedByName,
    uint Version);
