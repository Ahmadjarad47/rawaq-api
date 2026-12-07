namespace Rawaq.Application.Features.Insights.Sales.Common;

/// <summary>How the sales report groups: by time bucket (Kuwait weeks start on Sunday) or by door type, product or customer.</summary>
public static class SalesGroups
{
    public const string Day = "day";
    public const string Week = "week";
    public const string Month = "month";
    public const string DoorType = "door-type";
    public const string Product = "product";
    public const string Customer = "customer";

    public const int MaxDailyDays = 92;

    public static readonly IReadOnlyList<string> All = [Day, Week, Month, DoorType, Product, Customer];

    public static bool IsKnown(string? group) => group is not null && All.Contains(group);

    public static bool IsTime(string group) => group is Day or Week or Month;

    /// <summary>The first bucket that holds <paramref name="from"/>.</summary>
    public static DateOnly BucketStart(string group, DateOnly from) => group switch
    {
        Week => from.AddDays(-(int)from.DayOfWeek),
        Month => new DateOnly(from.Year, from.Month, 1),
        _ => from,
    };
}
