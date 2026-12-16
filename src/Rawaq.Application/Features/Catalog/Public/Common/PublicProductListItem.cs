using Rawaq.Application.Features.Catalog.Media.Common;

namespace Rawaq.Application.Features.Catalog.Public.Common;

/// <summary>An active product in the public list: the fields of <see cref="PublicProduct"/>, with the summary of its media instead of the photos (part 28, R14).</summary>
public sealed record PublicProductListItem(
    Guid Id,
    string Slug,
    string Type,
    string Family,
    string Name,
    string NameEn,
    int Width,
    int Height,
    decimal Price,
    IReadOnlyList<string> Colors,
    string? Description,
    MediaSummary Media);
