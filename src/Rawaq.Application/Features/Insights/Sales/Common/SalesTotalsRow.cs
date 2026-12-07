namespace Rawaq.Application.Features.Insights.Sales.Common;

/// <summary>The row of the sales totals statement.</summary>
internal sealed class SalesTotalsRow
{
    public decimal Sales { get; set; }

    public decimal Collected { get; set; }

    public int Orders { get; set; }

    public int Doors { get; set; }
}
