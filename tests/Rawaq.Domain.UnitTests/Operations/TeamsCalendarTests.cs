using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 16: the team capacity and user links (R1 to R4), the public holidays (R12), the calendar period (R5) and the over-booking (R10).</summary>
public sealed class TeamsCalendarTests
{
    private static readonly Guid UserA = Guid.CreateVersion7();
    private static readonly Guid UserB = Guid.CreateVersion7();

    private static TeamDraft Draft(IReadOnlyList<TeamMemberDraft>? members = null, int? capacity = null) =>
        new("فريق التركيب", "Installation", TeamKind.Installation, members ?? [new("خالد", UserA), new("ناصر", null)], true, capacity);

    [Fact]
    public void R1_a_new_team_takes_four_jobs_a_day_unless_told_and_an_edit_without_capacity_keeps_it()
    {
        var team = Team.Create(Draft()).Value;
        Assert.Equal(Team.DefaultCapacity, team.DailyCapacity);

        Assert.True(team.Update(Draft(capacity: 7), DateTimeOffset.UtcNow, null).IsSuccess);
        Assert.Equal(7, team.DailyCapacity);

        Assert.True(team.Update(Draft(), DateTimeOffset.UtcNow, null).IsSuccess);
        Assert.Equal(7, team.DailyCapacity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    [InlineData(-1)]
    public void R1_a_capacity_outside_1_to_20_is_refused(int capacity) => Assert.Equal(TeamErrors.CapacityInvalid, Team.Create(Draft(capacity: capacity)).Error);

    [Fact]
    public void R2_members_keep_their_user_links_in_order_and_an_edit_rewrites_them()
    {
        var team = Team.Create(Draft()).Value;
        var members = team.Members.OrderBy(m => m.Position).ToList();
        Assert.Equal(UserA, members[0].UserId);
        Assert.Null(members[1].UserId);

        Assert.True(team.Update(Draft([new("ناصر", UserB), new("خالد", UserA), new("بدر", null)]), DateTimeOffset.UtcNow, null).IsSuccess);
        Assert.Equal([UserB, UserA, null], team.Members.OrderBy(m => m.Position).Select(m => m.UserId));
        Assert.Equal(["ناصر", "خالد", "بدر"], team.Members.OrderBy(m => m.Position).Select(m => m.Name));
    }

    [Fact]
    public void R4_the_same_user_twice_in_a_team_is_refused() =>
        Assert.Equal(TeamErrors.UserDuplicate, Team.Create(Draft([new("خالد", UserA), new("خالد 2", UserA)])).Error);

    [Fact]
    public void The_plain_names_of_part_08_still_make_a_team_without_user_links()
    {
        var team = Team.Create(new TeamDraft("فريق", null, TeamKind.Delivery, ["أ", "ب"], true)).Value;

        Assert.All(team.Members, m => Assert.Null(m.UserId));
        Assert.Equal(2, team.Members.Count);
    }

    [Fact]
    public void R12_a_holiday_needs_a_day_and_a_name()
    {
        var day = new DateOnly(2027, 2, 25);

        Assert.Equal(HolidayErrors.DateInvalid, Holiday.Create(new HolidayDraft(null, "العيد الوطني", null)).Error);
        Assert.Equal(HolidayErrors.NameInvalid, Holiday.Create(new HolidayDraft(day, " ", null)).Error);
        Assert.Equal(HolidayErrors.NameInvalid, Holiday.Create(new HolidayDraft(day, "x", new string('a', 81))).Error);
        var holiday = Holiday.Create(new HolidayDraft(day, " العيد الوطني ", " ")).Value;
        Assert.Equal(("العيد الوطني", (string?)null, day), (holiday.Name, holiday.NameEn, holiday.Day));
    }

    [Fact]
    public void R5_no_period_is_the_current_sunday_to_saturday_week()
    {
        var wednesday = new DateOnly(2026, 12, 9);

        Assert.Equal((new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 12)), CalendarRules.Period(null, null, wednesday));
    }

    [Fact]
    public void R5_a_period_needs_both_ends_in_order_and_at_most_42_days()
    {
        var day = new DateOnly(2026, 12, 1);

        Assert.Equal((day, day.AddDays(41)), CalendarRules.Period(day, day.AddDays(41), day));
        Assert.Null(CalendarRules.Period(day, day.AddDays(42), day));
        Assert.Null(CalendarRules.Period(day.AddDays(1), day, day));
        Assert.Null(CalendarRules.Period(day, null, day));
        Assert.Null(CalendarRules.Period(null, day, day));
    }

    [Theory]
    [InlineData(3, 2, true)]
    [InlineData(2, 2, false)]
    [InlineData(0, 1, false)]
    public void R10_a_day_is_over_booked_above_the_capacity(int count, int capacity, bool over) => Assert.Equal(over, CalendarRules.IsOver(count, capacity));

    [Fact]
    public void R6_a_public_holiday_is_not_a_working_day_of_the_calendar()
    {
        var tuesday = new DateOnly(2026, 12, 15);
        var calendar = new WorkCalendar([0, 1, 2, 3, 4], [tuesday]);

        Assert.False(calendar.IsWorkDay(tuesday));
        Assert.True(calendar.IsHoliday(tuesday));
        Assert.True(calendar.IsWorkDay(tuesday.AddDays(1)));
        Assert.True(new WorkCalendar([0, 1, 2, 3, 4]).IsWorkDay(tuesday));
    }
}
