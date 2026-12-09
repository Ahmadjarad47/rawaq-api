namespace Rawaq.Application.Common.Time;

/// <summary>Kuwait calendar days (fixed +03:00, no daylight saving) as UTC instants, for inclusive from/to filters.</summary>
public static class KuwaitDays
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    /// <summary>The first instant of the day in Kuwait.</summary>
    public static DateTimeOffset StartOf(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime();

    /// <summary>The Kuwait calendar day an instant falls on.</summary>
    public static DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.ToOffset(Offset).DateTime);

    /// <summary>The first instant of the day after (an exclusive upper bound that includes the whole day).</summary>
    public static DateTimeOffset EndOf(DateOnly day) => StartOf(day.AddDays(1));
}
