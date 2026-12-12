namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>A source or a month of the win/loss report: how many quotes were created in it and how they ended.</summary>
internal sealed class WinLossGroupRow
{
    public string Key { get; set; } = string.Empty;

    public int Created { get; set; }

    public int Converted { get; set; }

    public int Lost { get; set; }
}
