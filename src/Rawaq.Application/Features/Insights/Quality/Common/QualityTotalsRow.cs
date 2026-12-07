namespace Rawaq.Application.Features.Insights.Quality.Common;

internal sealed class QualityTotalsRow
{
    public long Total { get; set; }

    public long Passes { get; set; }

    public long Reworks { get; set; }

    public long Rejects { get; set; }

    public long Firsts { get; set; }

    public long FirstPasses { get; set; }
}
