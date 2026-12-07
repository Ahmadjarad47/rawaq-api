namespace Rawaq.Domain.Operations;

/// <summary>
/// The factory working days (spec 08 R1), a pure service built from <c>settings.production.workingDays</c> (0 Sunday to 6 Saturday, the numbers of <see cref="DayOfWeek"/>). The load and the queue use it;
/// the front end <c>isWorkDay</c>, <c>firstWorkDay</c>, <c>addWorkDays</c> and <c>workDays</c>. The default is Sunday to Thursday (Kuwait).
/// </summary>
public sealed class WorkCalendar
{
    private readonly HashSet<int> _days;

    public WorkCalendar(IEnumerable<int> workingDays) => _days = [.. workingDays.Where(d => d is >= 0 and <= 6)];

    public static WorkCalendar Default => new([0, 1, 2, 3, 4]);

    public bool IsWorkDay(DateOnly day) => _days.Contains((int)day.DayOfWeek);

    /// <summary>The first working day on or after <paramref name="from"/> (the day itself when it works; with no working day at all, the day).</summary>
    public DateOnly FirstWorkDay(DateOnly from)
    {
        if (_days.Count == 0)
        {
            return from;
        }

        var day = from;
        for (var i = 0; i < 7 && !IsWorkDay(day); i++)
        {
            day = day.AddDays(1);
        }

        return day;
    }

    /// <summary>The day <paramref name="n"/> working days after <paramref name="from"/> (which need not be a working day). With no working day at all the days are plain calendar days.</summary>
    public DateOnly AddWorkDays(DateOnly from, int n)
    {
        if (_days.Count == 0)
        {
            return from.AddDays(n);
        }

        var day = from;
        for (var left = n; left > 0;)
        {
            day = day.AddDays(1);
            if (IsWorkDay(day))
            {
                left--;
            }
        }

        return day;
    }

    /// <summary>The next <paramref name="n"/> working days starting from <paramref name="from"/> (inclusive when it is a working day).</summary>
    public IReadOnlyList<DateOnly> WorkDays(DateOnly from, int n)
    {
        var result = new List<DateOnly>(n);
        var day = FirstWorkDay(from);
        while (result.Count < n)
        {
            result.Add(day);
            day = AddWorkDays(day, 1);
        }

        return result;
    }
}
