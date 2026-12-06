namespace Rawaq.Application.Features.Catalog.Products.Common;

/// <summary>The filters of the admin product list. <c>Sort</c> is <c>name</c>, <c>price</c>, <c>type</c> or <c>family</c>, with <c>-</c> in front for descending.</summary>
public sealed record ProductFilter(bool? Active, string? Type, string? Family, string? Q, string? Sort)
{
    public static readonly IReadOnlyList<string> SortFields = ["name", "price", "type", "family"];
}
