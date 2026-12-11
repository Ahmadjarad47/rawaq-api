namespace Rawaq.Application.Features.Insights.Quotes.Common;

/// <summary>One loss reason of the win/loss report (the code <c>unknown</c> for a quote lost before part 22).</summary>
internal sealed class WinLossReasonRow
{
    public string Code { get; set; } = string.Empty;

    public string Ar { get; set; } = string.Empty;

    public string En { get; set; } = string.Empty;

    public int Count { get; set; }

    public decimal Value { get; set; }
}
