namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>The row of the win/loss totals statement.</summary>
internal sealed class WinLossTotalsRow
{
    public int Created { get; set; }

    public int Converted { get; set; }

    public int Lost { get; set; }

    public int Open { get; set; }

    public int Expired { get; set; }

    public decimal ConvertedValue { get; set; }

    public decimal LostValue { get; set; }

    public decimal? AvgDays { get; set; }
}
