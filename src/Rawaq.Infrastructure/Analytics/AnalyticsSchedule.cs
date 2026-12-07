using Rawaq.Application.Common.Time;

namespace Rawaq.Infrastructure.Analytics;

/// <summary>When a daily job runs next: a fixed time of day in Kuwait.</summary>
internal static class AnalyticsSchedule
{
    public static TimeSpan UntilNext(DateTimeOffset now, int hour, int minute)
    {
        var local = KuwaitTime.Local(now);
        var next = local.Date.AddHours(hour).AddMinutes(minute);
        if (next <= local)
        {
            next = next.AddDays(1);
        }

        return next - local;
    }
}
