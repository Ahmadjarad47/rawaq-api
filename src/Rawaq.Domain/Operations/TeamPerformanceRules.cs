namespace Rawaq.Domain.Operations;

/// <summary>The pure rules of the team performance report (part 24, spec section 4): the period, on time, the percentages, the working days, the daily rate and the commission.</summary>
public static class TeamPerformanceRules
{
    /// <summary>R1: the longest period of the report, in days.</summary>
    public const int MaxRangeDays = 366;

    /// <summary>R1: <paramref name="from"/> is not after <paramref name="to"/> and the period is at most 366 days.</summary>
    public static bool IsRangeValid(DateOnly from, DateOnly to) => from <= to && to.DayNumber - from.DayNumber < MaxRangeDays;

    /// <summary>R4: a done job is on time when it finished on the first day it was put on, or before.</summary>
    public static bool IsOnTime(DateOnly completedOn, DateOnly firstJobDate) => completedOn <= firstJobDate;

    /// <summary>R4: on time divided by done, as a percentage with one decimal; null when nothing was done.</summary>
    public static decimal? OnTimePct(int onTime, int done) => done == 0 ? null : Math.Round(onTime * 100m / done, 1, MidpointRounding.AwayFromZero);

    /// <summary>R6: the days of the period that are working days of the factory and not the Kuwait weekend, up to today when the period reaches forward.</summary>
    public static int WorkDays(DateOnly from, DateOnly to, DateOnly today, WorkCalendar calendar)
    {
        var last = to < today ? to : today;
        var count = 0;
        for (var day = from; day <= last; day = day.AddDays(1))
        {
            if (calendar.IsWorkDay(day) && !JobRules.IsWeekend(day))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>R6: done jobs per working day with two decimals; null when the period has no working day.</summary>
    public static decimal? PerWorkDay(int done, int workDays) => workDays == 0 ? null : Math.Round(done / (decimal)workDays, 2, MidpointRounding.AwayFromZero);

    /// <summary>R9: the rate of the kind times the done jobs, three decimals.</summary>
    public static decimal Commission(decimal ratePerJob, int done) => Math.Round(ratePerJob * done, 3, MidpointRounding.AwayFromZero);

    /// <summary>R8: the mean of several teams' ratings weighted by their review counts, one decimal; null when there is no review.</summary>
    public static decimal? WeightedRating(IEnumerable<(decimal Average, int Count)> ratings)
    {
        var list = ratings.Where(r => r.Count > 0).ToList();
        var count = list.Sum(r => r.Count);
        return count == 0 ? null : Math.Round(list.Sum(r => r.Average * r.Count) / count, 1, MidpointRounding.AwayFromZero);
    }
}
