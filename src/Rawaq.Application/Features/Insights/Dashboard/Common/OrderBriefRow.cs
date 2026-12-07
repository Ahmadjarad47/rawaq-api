namespace Rawaq.Application.Features.Insights.Dashboard.Common;

internal sealed class OrderBriefRow
{
    public Guid OrderId { get; set; }

    public string OrderNo { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public DateOnly DueDate { get; set; }

    public decimal Due { get; set; }

    public int Stage { get; set; }
}
