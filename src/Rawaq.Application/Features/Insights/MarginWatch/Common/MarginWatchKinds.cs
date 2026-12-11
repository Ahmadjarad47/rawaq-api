namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>The words of the margin watch: the document kinds, the sorts (R14), the reasons (R7) and the link of its notifications.</summary>
public static class MarginWatchKinds
{
    public const string Quote = "quote";
    public const string Order = "order";

    public const string SortMargin = "margin";
    public const string SortImpact = "impact";
    public const string SortDate = "date";

    public const string ReasonMaterials = "materials";
    public const string ReasonPrice = "price";

    public const int MaxDrivers = 3;
    public const decimal MaxFilterMargin = 90m;

    /// <summary>Where the notifications of the margin watch lead (the accounting tab).</summary>
    public const string Link = "/admin/accounting/margin-watch";

    public static bool IsKind(string? kind) => kind is null or Quote or Order;

    public static bool IsSort(string? sort) => sort is null or SortMargin or SortImpact or SortDate;
}
