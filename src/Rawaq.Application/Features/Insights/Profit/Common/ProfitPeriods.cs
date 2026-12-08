namespace Rawaq.Application.Features.Insights.Profit.Common;

/// <summary>R9: the periods of the profit report, on <c>order_date</c> (the front end <c>periodStart</c>).</summary>
public static class ProfitPeriods
{
    public const string Month = "month";
    public const string Last30Days = "d30";
    public const string Year = "year";
    public const string All = "all";

    /// <summary>Spec 11: an explicit from..to range (both given); not accepted as a <c>period</c> value.</summary>
    public const string Custom = "custom";

    public static bool IsKnown(string? period) => period is Month or Last30Days or Year or All;

    /// <summary>The first day counted, or null for <c>all</c>.</summary>
    public static DateOnly? Start(string period, DateOnly today) => period switch
    {
        Month => new DateOnly(today.Year, today.Month, 1),
        Last30Days => today.AddDays(-30),
        Year => new DateOnly(today.Year, 1, 1),
        _ => null,
    };
}
