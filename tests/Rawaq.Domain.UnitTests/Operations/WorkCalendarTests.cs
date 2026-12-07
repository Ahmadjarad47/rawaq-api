using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 08 R1: the factory working days come from the settings (0 Sunday to 6 Saturday); the front end <c>isWorkDay</c>, <c>firstWorkDay</c>, <c>addWorkDays</c> and <c>workDays</c>.</summary>
public sealed class WorkCalendarTests
{
    // 2026-12-06 is a Sunday.
    private static readonly DateOnly Sunday = new(2026, 12, 6);
    private static readonly DateOnly Thursday = new(2026, 12, 10);
    private static readonly DateOnly Friday = new(2026, 12, 11);
    private static readonly DateOnly Saturday = new(2026, 12, 12);

    [Fact]
    public void The_default_week_works_from_Sunday_to_Thursday()
    {
        var calendar = WorkCalendar.Default;

        Assert.True(calendar.IsWorkDay(Sunday));
        Assert.True(calendar.IsWorkDay(Thursday));
        Assert.False(calendar.IsWorkDay(Friday));
        Assert.False(calendar.IsWorkDay(Saturday));
    }

    [Fact]
    public void The_first_work_day_is_the_day_itself_when_it_works_and_the_next_Sunday_from_the_weekend()
    {
        var calendar = WorkCalendar.Default;

        Assert.Equal(Thursday, calendar.FirstWorkDay(Thursday));
        Assert.Equal(new DateOnly(2026, 12, 13), calendar.FirstWorkDay(Friday));
        Assert.Equal(new DateOnly(2026, 12, 13), calendar.FirstWorkDay(Saturday));
    }

    [Fact]
    public void Adding_work_days_skips_the_weekend_and_zero_stays_on_the_day()
    {
        var calendar = WorkCalendar.Default;

        Assert.Equal(Sunday, calendar.AddWorkDays(Sunday, 0));
        Assert.Equal(new DateOnly(2026, 12, 7), calendar.AddWorkDays(Sunday, 1));
        Assert.Equal(new DateOnly(2026, 12, 13), calendar.AddWorkDays(Thursday, 1));
        Assert.Equal(new DateOnly(2026, 12, 14), calendar.AddWorkDays(Thursday, 2));
        Assert.Equal(new DateOnly(2026, 12, 13), calendar.AddWorkDays(Friday, 1));
        Assert.Equal(new DateOnly(2026, 12, 20), calendar.AddWorkDays(Sunday, 10));
    }

    [Fact]
    public void Work_days_start_from_the_first_working_day_and_never_include_the_weekend()
    {
        var days = WorkCalendar.Default.WorkDays(Thursday, 7);

        Assert.Equal(
            [new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 20)],
            days);
    }

    [Fact]
    public void A_shorter_working_week_from_the_settings_drops_Thursday()
    {
        var calendar = new WorkCalendar([0, 1, 2, 3]);

        Assert.False(calendar.IsWorkDay(Thursday));
        Assert.Equal(new DateOnly(2026, 12, 13), calendar.FirstWorkDay(Thursday));
        Assert.DoesNotContain(Thursday, calendar.WorkDays(Sunday, 8));
        Assert.Equal(new DateOnly(2026, 12, 13), calendar.AddWorkDays(new DateOnly(2026, 12, 9), 1));
    }

    [Fact]
    public void With_no_working_day_the_days_are_calendar_days_and_nothing_loops()
    {
        var calendar = new WorkCalendar([]);

        Assert.Equal(Friday, calendar.FirstWorkDay(Friday));
        Assert.Equal(Saturday, calendar.AddWorkDays(Friday, 1));
    }
}
