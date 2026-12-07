namespace Rawaq.Application.Features.Insights.Delivery.Common;

internal sealed class DeliveryRow
{
    public long Today { get; set; }

    public long Week { get; set; }

    public long Failed { get; set; }

    public long Open { get; set; }
}
