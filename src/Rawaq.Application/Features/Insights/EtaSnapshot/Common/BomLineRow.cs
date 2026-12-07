namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

internal sealed class BomLineRow
{
    public Guid ProductId { get; set; }

    public string MaterialKey { get; set; } = string.Empty;

    public decimal Qty { get; set; }

    public string? Color { get; set; }

    public bool ScalesWithArea { get; set; }
}
