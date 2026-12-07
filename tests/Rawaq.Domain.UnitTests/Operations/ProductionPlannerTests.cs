using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 08 R2 to R5: the load and the queue estimate, the cases of the front end <c>production.ts</c> (its functions give the same numbers on the same day).</summary>
public sealed class ProductionPlannerTests
{
    // 2026-12-06 is a Sunday: the first working day.
    private static readonly DateOnly Today = new(2026, 12, 6);
    private static readonly WorkCalendar Calendar = WorkCalendar.Default;

    private static PlannerStation S(int doors, bool active = true) => new(Guid.NewGuid(), active, doors);

    private static PlannerStation[] Line(bool finishingActive = true) => [S(18), S(14), S(12, finishingActive), S(20)];

    private static PlannerOrder O(string no, int doors, int dueInDays, int stage = 1) => new(Guid.NewGuid(), no, doors, Today.AddDays(dueInDays), stage);

    [Fact]
    public void R2_the_capacity_is_the_slowest_active_station_and_zero_without_stations()
    {
        Assert.Equal(12, ProductionPlanner.DailyCapacity(Line()));
        Assert.Equal(14, ProductionPlanner.DailyCapacity(Line(finishingActive: false)));
        Assert.Equal(0, ProductionPlanner.DailyCapacity([S(10, active: false)]));
        Assert.Equal(0, ProductionPlanner.DailyCapacity([]));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 20)]
    [InlineData(2, 40)]
    [InlineData(3, 60)]
    [InlineData(5, 100)]
    [InlineData(7, 100)]
    public void R3_progress_is_the_stage_over_five_in_percent(int stage, int progress) => Assert.Equal(progress, ProductionPlanner.Progress(stage));

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(5, false)]
    public void R3_only_the_measure_and_production_stages_are_on_the_floor(int stage, bool onFloor) => Assert.Equal(onFloor, ProductionPlanner.IsOnFloor(stage));

    [Fact]
    public void R4_the_doors_of_an_order_spread_evenly_over_the_work_days_up_to_the_due_date()
    {
        // Sunday 6 to Thursday 10 = 5 work days, 10 doors: 2 a day.
        var doors = ProductionPlanner.OrderDailyDoors(O("A", 10, 4), Today, Calendar);

        Assert.Equal(5, doors.Count);
        Assert.All(doors.Values, v => Assert.Equal(2d, v));
        Assert.DoesNotContain(new DateOnly(2026, 12, 11), doors.Keys);
    }

    [Fact]
    public void R4_a_late_order_has_all_its_doors_on_the_first_day()
    {
        var doors = ProductionPlanner.OrderDailyDoors(O("A", 9, -5), Today, Calendar);

        var only = Assert.Single(doors);
        Assert.Equal(Today, only.Key);
        Assert.Equal(9d, only.Value);
    }

    [Fact]
    public void R4_the_first_day_is_the_next_work_day_when_today_is_the_weekend()
    {
        var friday = new DateOnly(2026, 12, 11);

        var doors = ProductionPlanner.OrderDailyDoors(new PlannerOrder(Guid.NewGuid(), "A", 4, friday.AddDays(2), 1), friday, Calendar);

        Assert.Equal(new DateOnly(2026, 12, 13), doors.Keys.Min());
    }

    [Fact]
    public void R4_the_span_of_one_order_is_at_most_120_work_days_after_the_first()
    {
        var doors = ProductionPlanner.OrderDailyDoors(O("A", 100, 400), Today, Calendar);

        Assert.True(doors.Count <= 121);
    }

    [Fact]
    public void R4_the_load_rounds_to_one_decimal_and_marks_the_days_over_capacity()
    {
        var stations = Line();
        // 40 doors due in 2 work days (Sunday and Monday): 20 a day against 12 at the slowest station.
        var days = Calendar.WorkDays(Today, 3);
        var orders = new[] { O("A", 40, 1) };

        var load = ProductionPlanner.StationLoad(orders, stations, days, Today, Calendar);

        var finishing = load[2].Days;
        Assert.Equal(20m, finishing[0].Planned);
        Assert.Equal(12, finishing[0].Capacity);
        Assert.True(finishing[0].Over);
        Assert.Equal(100, finishing[0].Pct);
        Assert.Equal(0m, finishing[2].Planned);
        Assert.False(finishing[2].Over);
        Assert.Equal(0, finishing[2].Pct);

        // The cutting station (18 a day): 20 planned is over as well, 100 percent.
        Assert.True(load[0].Days[0].Over);
    }

    [Fact]
    public void R4_a_third_of_a_door_rounds_to_one_decimal_and_the_percentage_to_a_whole_number()
    {
        var stations = new[] { S(10) };
        // 1 door over 3 work days (Sun, Mon, Tue due on Tuesday = +2): 0.333 -> 0.3; 0.3 / 10 = 3%.
        var load = ProductionPlanner.StationLoad([O("A", 1, 2)], stations, [Today], Today, Calendar);

        var day = load[0].Days[0];
        Assert.Equal(0.3m, day.Planned);
        Assert.Equal(3, day.Pct);
        Assert.False(day.Over);
    }

    [Fact]
    public void R4_a_stopped_station_has_no_capacity_and_no_load()
    {
        var stopped = S(12, active: false);

        var load = ProductionPlanner.StationLoad([O("A", 10, 0)], [stopped], [Today], Today, Calendar);

        var day = load[0].Days[0];
        Assert.Equal(0m, day.Planned);
        Assert.Equal(0, day.Capacity);
        Assert.Equal(0, day.Pct);
        Assert.False(day.Over);
    }

    [Fact]
    public void R5_the_queue_runs_the_orders_by_due_date_through_the_slowest_station()
    {
        var stations = Line(); // capacity 12
        var orders = new[] { O("B", 10, 5), O("A", 8, 2), O("C", 30, 9) };

        var rows = ProductionPlanner.Queue(orders, stations, Today, Calendar);

        Assert.Equal(["A", "B", "C"], rows.Select(r => r.No));
        // A: 8 doors, start day 0, end day ceil(8/12)-1 = 0 -> Sunday. B: cumulative 8 -> start day 0, end ceil(18/12)-1 = 1 -> Monday.
        Assert.Equal(Today, rows[0].StartDate);
        Assert.Equal(Today, rows[0].EtaDate);
        Assert.Equal(Today, rows[1].StartDate);
        Assert.Equal(new DateOnly(2026, 12, 7), rows[1].EtaDate);
        // C: cumulative 18 -> start day 1 (Monday), end ceil(48/12)-1 = 3 -> Wednesday 9.
        Assert.Equal(new DateOnly(2026, 12, 7), rows[2].StartDate);
        Assert.Equal(new DateOnly(2026, 12, 9), rows[2].EtaDate);
    }

    [Fact]
    public void R5_late_by_days_counts_calendar_days_after_the_due_date_and_never_goes_negative()
    {
        var orders = new[] { O("A", 24, 0), O("B", 1, 30) };

        var rows = ProductionPlanner.Queue(orders, Line(), Today, Calendar);

        // A: due today, 24 doors at 12 a day finish on day 1 (Monday): 1 day late.
        Assert.Equal(1, rows[0].LateByDays);
        Assert.Equal(0, rows[1].LateByDays);
    }

    [Fact]
    public void R5_progress_and_stage_come_from_the_order()
    {
        var rows = ProductionPlanner.Queue([O("A", 5, 3, stage: 0), O("B", 5, 4, stage: 1)], Line(), Today, Calendar);

        Assert.Equal((0, 0), (rows[0].Progress, rows[0].Stage));
        Assert.Equal((20, 1), (rows[1].Progress, rows[1].Stage));
    }

    [Fact]
    public void R5_orders_with_the_same_due_date_keep_the_order_number_sequence()
    {
        var rows = ProductionPlanner.Queue([O("ORD-2026-00009", 5, 3), O("ORD-2026-00002", 5, 3)], Line(), Today, Calendar);

        Assert.Equal(["ORD-2026-00002", "ORD-2026-00009"], rows.Select(r => r.No));
    }

    [Fact]
    public void R5_without_capacity_every_date_is_the_first_work_day()
    {
        var rows = ProductionPlanner.Queue([O("A", 50, 9), O("B", 50, 10)], [S(12, active: false)], Today, Calendar);

        Assert.All(rows, r =>
        {
            Assert.Equal(Today, r.StartDate);
            Assert.Equal(Today, r.EtaDate);
        });
    }

    [Fact]
    public void R5_the_queue_starts_from_the_first_work_day_when_today_is_the_weekend()
    {
        var friday = new DateOnly(2026, 12, 11);

        var rows = ProductionPlanner.Queue([new PlannerOrder(Guid.NewGuid(), "A", 5, friday.AddDays(5), 1)], Line(), friday, Calendar);

        Assert.Equal(new DateOnly(2026, 12, 13), rows[0].StartDate);
    }

    [Fact]
    public void Disabling_the_finishing_station_raises_the_capacity_to_the_next_slowest_one()
    {
        var withFinishing = ProductionPlanner.Queue([O("A", 28, 9)], Line(), Today, Calendar);
        var without = ProductionPlanner.Queue([O("A", 28, 9)], Line(finishingActive: false), Today, Calendar);

        // 28 doors: at 12 a day the last leaves on day 2 (Tuesday), at 14 a day on day 1 (Monday).
        Assert.Equal(new DateOnly(2026, 12, 8), withFinishing[0].EtaDate);
        Assert.Equal(new DateOnly(2026, 12, 7), without[0].EtaDate);
    }
}
