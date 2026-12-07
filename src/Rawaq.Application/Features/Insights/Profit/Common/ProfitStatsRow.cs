namespace Rawaq.Application.Features.Insights.Profit.Common;

internal sealed class ProfitStatsRow
{
    public decimal Revenue { get; set; }

    public decimal Cost { get; set; }

    public long OrdersCosted { get; set; }

    public long OrdersMissingCost { get; set; }
}
