namespace Rawaq.Application.Features.Insights.Sales.Common;

/// <summary>The row the grouped sales statements return (columns aliased in snake_case of the property names).</summary>
internal sealed class SalesRow
{
    public string Key { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public decimal Sales { get; set; }

    public decimal? Collected { get; set; }

    public int Orders { get; set; }

    public int? Doors { get; set; }

    public decimal? Qty { get; set; }
}
