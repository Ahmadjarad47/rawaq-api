namespace Rawaq.Application.Features.Insights.Revenue.Common;

/// <summary>The row the monthly statement returns (columns aliased as the property names).</summary>
internal sealed class MonthRow
{
    public string Month { get; set; } = string.Empty;

    public decimal Sales { get; set; }

    public decimal Collected { get; set; }
}
