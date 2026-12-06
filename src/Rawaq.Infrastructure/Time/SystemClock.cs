using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Infrastructure.Time;

/// <summary><see cref="IClock"/> over <see cref="TimeProvider"/> (a fake one in tests). Business dates are Asia/Kuwait.</summary>
public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    private static readonly TimeZoneInfo Kuwait = FindKuwait();

    public DateTimeOffset UtcNow => timeProvider.GetUtcNow().ToUniversalTime();

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(UtcNow, Kuwait).DateTime);

    private static TimeZoneInfo FindKuwait()
    {
        foreach (var id in new[] { "Asia/Kuwait", "Arab Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
                // try the next id
            }
        }

        // Kuwait has no daylight saving: a fixed +03:00 is exact.
        return TimeZoneInfo.CreateCustomTimeZone("Asia/Kuwait", TimeSpan.FromHours(3), "Kuwait", "Kuwait");
    }
}
