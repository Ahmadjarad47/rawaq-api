namespace Rawaq.Application.Features.Insights.Profit.Common;

internal sealed class ProfitGroupRow
{
    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public long Qty { get; set; }

    public decimal Revenue { get; set; }

    public decimal Cost { get; set; }
}
