namespace Rawaq.Domain.Operations;

/// <summary>The pure rules of the delivery calendar (spec 16): the period it shows and the over-booking of a team day.</summary>
public static class CalendarRules
{
    /// <summary>R5: a month view is six weeks.</summary>
    public const int MaxDays = 42;

    /// <summary>R5: both ends or none (the current Sunday to Saturday week), the start not after the end, at most 42 days; null when the period is not allowed.</summary>
    public static (DateOnly From, DateOnly To)? Period(DateOnly? from, DateOnly? to, DateOnly today)
    {
        if (from is null && to is null)
        {
            var start = JobRules.WeekStart(today);
            return (start, start.AddDays(6));
        }

        if (from is not { } f || to is not { } t || f > t || t.DayNumber - f.DayNumber >= MaxDays)
        {
            return null;
        }

        return (f, t);
    }

    /// <summary>R10: a team day is over-booked when it holds more jobs and visits than the team takes a day.</summary>
    public static bool IsOver(int count, int capacity) => count > capacity;
}
