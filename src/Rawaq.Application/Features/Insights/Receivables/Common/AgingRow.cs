namespace Rawaq.Application.Features.Insights.Receivables.Common;

internal sealed class AgingRow
{
    public Guid CustomerId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public decimal B30 { get; set; }

    public decimal B60 { get; set; }

    public decimal B90 { get; set; }

    public decimal Total { get; set; }
}
