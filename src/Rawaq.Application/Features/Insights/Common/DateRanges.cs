namespace Rawaq.Application.Features.Insights.Common;

/// <summary>Spec 11 R9: the period reports take any range up to two years.</summary>
internal static class DateRanges
{
    public const int MaxDays = 731;

    public static bool IsValid(DateOnly from, DateOnly to) => from <= to && to.DayNumber - from.DayNumber < MaxDays;
}
