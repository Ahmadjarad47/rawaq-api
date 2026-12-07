namespace Rawaq.Application.Features.Analytics.Daily.Common;

internal sealed class DailyStatsRow
{
    public DateOnly Day { get; set; }

    public int Views { get; set; }

    public int Sessions { get; set; }

    public int Uniques { get; set; }

    public decimal BounceRate { get; set; }

    public int AvgSessionSec { get; set; }

    public string Pages { get; set; } = "{}";

    public string Sources { get; set; } = "{}";

    public string Devices { get; set; } = "{}";

    public string Regions { get; set; } = "{}";

    public string Funnel { get; set; } = "{}";

    public string HourlyViews { get; set; } = string.Empty;

    public string HourlySessions { get; set; } = string.Empty;
}
