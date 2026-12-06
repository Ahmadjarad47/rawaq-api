using Rawaq.Domain.Catalog;

namespace Rawaq.Api.Endpoints.Catalog.Products.Common;

/// <summary>
/// The body of create and update. <c>type</c>, <c>family</c> and <c>colors</c> are lookup codes (door-type, door-family, door-color);
/// <c>slug</c> is optional (made from <c>nameEn</c> on create, kept on update).
/// </summary>
public sealed record ProductRequest(
    string Type,
    string Family,
    string Name,
    string NameEn,
    int Width,
    int Height,
    decimal Price,
    IReadOnlyList<string>? Colors,
    bool Active,
    string? Description,
    string? Slug)
{
    public ProductDraft ToDraft() => new(
        Type ?? string.Empty, Family ?? string.Empty, Name ?? string.Empty, NameEn ?? string.Empty, Width, Height, Price, Colors ?? [], Active,
        Description, Slug);
}
