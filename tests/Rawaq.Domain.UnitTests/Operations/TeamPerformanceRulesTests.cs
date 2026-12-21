using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 24 section 4: R1 the period, R4 on time, R6 working days, R8 the weighted rating, R9 the commission.</summary>
public sealed class TeamPerformanceRulesTests
{
    private static readonly DateOnly Sunday = new(2026, 1, 4);

    [Theory]
    [InlineData("2026-01-01", "2026-01-31", true)]
    [InlineData("2026-01-05", "2026-01-05", true)]
    [InlineData("2026-01-06", "2026-01-05", false)]
    [InlineData("2025-01-01", "2025-12-31", true)]
    [InlineData("2025-01-01", "2026-01-01", true)]
    [InlineData("2025-01-01", "2026-01-02", false)]
    public void R1_the_period_is_ordered_and_at_most_366_days(string from, string to, bool valid) =>
        Assert.Equal(valid, TeamPerformanceRules.IsRangeValid(DateOnly.Parse(from, System.Globalization.CultureInfo.InvariantCulture), DateOnly.Parse(to, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void R1_a_leap_year_of_366_days_is_the_longest_period()
    {
        Assert.True(TeamPerformanceRules.IsRangeValid(new DateOnly(2028, 1, 1), new DateOnly(2028, 12, 31)));
        Assert.False(TeamPerformanceRules.IsRangeValid(new DateOnly(2028, 1, 1), new DateOnly(2029, 1, 1)));
    }

    [Fact]
    public void R4_a_job_done_on_its_first_day_or_before_is_on_time_and_one_day_later_is_not()
    {
        Assert.True(TeamPerformanceRules.IsOnTime(Sunday, Sunday));
        Assert.True(TeamPerformanceRules.IsOnTime(Sunday.AddDays(-2), Sunday));
        Assert.False(TeamPerformanceRules.IsOnTime(Sunday.AddDays(2), Sunday));
    }

    [Theory]
    [InlineData(3, 4, 75.0)]
    [InlineData(1, 3, 33.3)]
    [InlineData(2, 3, 66.7)]
    [InlineData(4, 4, 100.0)]
    public void R4_the_percentage_has_one_decimal(int onTime, int done, double expected) =>
        Assert.Equal(Math.Round((decimal)expected, 1), TeamPerformanceRules.OnTimePct(onTime, done)); // .NET 11: (decimal)33.3d is exact (33.29999...).

    [Fact]
    public void R4_with_nothing_done_there_is_no_percentage() => Assert.Null(TeamPerformanceRules.OnTimePct(0, 0));

    [Fact]
    public void S24_5_a_week_has_five_working_days_and_ten_done_jobs_are_two_a_day()
    {
        var days = TeamPerformanceRules.WorkDays(Sunday, Sunday.AddDays(6), new DateOnly(2026, 12, 1), WorkCalendar.Default);

        Assert.Equal(5, days);
        Assert.Equal(2.00m, TeamPerformanceRules.PerWorkDay(10, days));
    }

    [Fact]
    public void S24_5_a_period_of_only_a_friday_and_a_saturday_has_no_working_day_and_no_rate()
    {
        var days = TeamPerformanceRules.WorkDays(new DateOnly(2026, 1, 9), new DateOnly(2026, 1, 10), new DateOnly(2026, 12, 1), WorkCalendar.Default);

        Assert.Equal(0, days);
        Assert.Null(TeamPerformanceRules.PerWorkDay(0, days));
    }

    [Fact]
    public void R6_a_factory_that_works_on_friday_still_skips_the_kuwait_weekend()
    {
        var calendar = new WorkCalendar([0, 1, 2, 3, 4, 5, 6]);

        Assert.Equal(5, TeamPerformanceRules.WorkDays(Sunday, Sunday.AddDays(6), new DateOnly(2026, 12, 1), calendar));
    }

    [Fact]
    public void R6_a_period_that_reaches_forward_counts_only_up_to_today()
    {
        // Sunday to Saturday with today on Tuesday: Sunday, Monday and Tuesday.
        Assert.Equal(3, TeamPerformanceRules.WorkDays(Sunday, Sunday.AddDays(6), Sunday.AddDays(2), WorkCalendar.Default));
        Assert.Equal(0, TeamPerformanceRules.WorkDays(Sunday.AddDays(3), Sunday.AddDays(6), Sunday, WorkCalendar.Default));
    }

    [Fact]
    public void S24_6_the_commission_is_the_rate_times_the_done_jobs_with_three_decimals()
    {
        Assert.Equal(30.000m, TeamPerformanceRules.Commission(5.000m, 6));
        Assert.Equal(0.000m, TeamPerformanceRules.Commission(0m, 9));
        Assert.Equal(2.499m, TeamPerformanceRules.Commission(0.833m, 3));
    }

    [Fact]
    public void R8_the_rating_of_a_group_is_weighted_by_the_review_counts_and_null_without_reviews()
    {
        Assert.Equal(4.2m, TeamPerformanceRules.WeightedRating([(5m, 1), (4m, 4)]));
        Assert.Null(TeamPerformanceRules.WeightedRating([]));
        Assert.Null(TeamPerformanceRules.WeightedRating([(5m, 0)]));
    }
}
