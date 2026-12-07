namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

internal sealed class BomRow
{
    public Guid ProductId { get; set; }

    public int RefWidth { get; set; }

    public int RefHeight { get; set; }

    public decimal Cutting { get; set; }

    public decimal Assembly { get; set; }

    public decimal Finishing { get; set; }

    public decimal Packing { get; set; }
}
