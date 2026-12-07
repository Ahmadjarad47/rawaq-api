namespace Rawaq.Application.Features.Insights.Dashboard.Common;

internal sealed class LowStockRow
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Qty { get; set; }

    public decimal MinQty { get; set; }

    public string Unit { get; set; } = string.Empty;
}
