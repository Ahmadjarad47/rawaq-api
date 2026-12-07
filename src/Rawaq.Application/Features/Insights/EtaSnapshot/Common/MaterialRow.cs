namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

internal sealed class MaterialRow
{
    public string MaterialKey { get; set; } = string.Empty;

    public decimal Qty { get; set; }

    public decimal MinQty { get; set; }

    public int? LeadDays { get; set; }
}
