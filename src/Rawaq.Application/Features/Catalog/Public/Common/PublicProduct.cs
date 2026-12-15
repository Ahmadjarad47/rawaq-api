using Rawaq.Application.Features.Catalog.Media.Common;

namespace Rawaq.Application.Features.Catalog.Public.Common;

/// <summary>An active product as the public site reads it (no version, no active flag), with its photos and model (part 28, R14).</summary>
public sealed record PublicProduct(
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
    MediaDetail Media);
