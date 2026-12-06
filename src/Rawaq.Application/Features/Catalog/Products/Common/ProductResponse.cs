namespace Rawaq.Application.Features.Catalog.Products.Common;

/// <summary>One product with its colour codes (in display order), for the detail screen and after a save.</summary>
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
    uint Version);
