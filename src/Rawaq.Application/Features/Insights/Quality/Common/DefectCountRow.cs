namespace Rawaq.Application.Features.Insights.Quality.Common;

internal sealed class DefectCountRow
{
    public string ItemCode { get; set; } = string.Empty;

    public long Count { get; set; }
}
