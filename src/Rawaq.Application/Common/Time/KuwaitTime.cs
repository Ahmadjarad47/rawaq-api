namespace Rawaq.Application.Common.Time;

/// <summary>The Kuwait calendar day and hour of an instant (fixed +03:00, no daylight saving).</summary>
public static class KuwaitTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    public static DateTime Local(DateTimeOffset instant) => instant.ToOffset(Offset).DateTime;

    public static DateOnly DayOf(DateTimeOffset instant) => DateOnly.FromDateTime(Local(instant));

    public static int HourOf(DateTimeOffset instant) => Local(instant).Hour;
}
