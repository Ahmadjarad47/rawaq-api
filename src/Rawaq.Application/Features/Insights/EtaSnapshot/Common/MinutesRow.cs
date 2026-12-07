namespace Rawaq.Application.Features.Insights.EtaSnapshot.Common;

internal sealed class MinutesRow
{
    public decimal? Cutting { get; set; }

    public decimal? Assembly { get; set; }

    public decimal? Finishing { get; set; }

    public decimal? Packing { get; set; }
}
