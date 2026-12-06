namespace Rawaq.Domain.Catalog;

/// <summary>What a client sends for a product (create or update). <c>Slug</c> is optional (made from the English name).</summary>
public sealed record ProductDraft(
    string Type,
    string Family,
    string Name,
    string NameEn,
    int Width,
    int Height,
    decimal Price,
    IReadOnlyList<string> Colors,
    bool Active,
    string? Description = null,
    string? Slug = null);
