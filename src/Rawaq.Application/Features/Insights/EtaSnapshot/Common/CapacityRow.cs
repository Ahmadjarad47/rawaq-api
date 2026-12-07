namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

internal sealed class CapacityRow
{
    public string Kind { get; set; } = string.Empty;

    public long DoorsPerDay { get; set; }
}
