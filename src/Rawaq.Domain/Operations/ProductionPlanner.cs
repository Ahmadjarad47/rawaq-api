namespace Rawaq.Domain.Operations;

/// <summary>
/// The production load and the queue estimate (spec 08 R2 to R5), ported from the front end <c>production.ts</c> with the working days from the settings. A pure service: the caller gives the orders that
/// are on the floor (active, stage 0 or 1: R3), the stations and the calendar. The arithmetic is sequential (running totals), so it is not written in SQL.
/// </summary>
public static class ProductionPlanner
{
    /// <summary>The longest span a single order is spread over (the front end limit).</summary>
    public const int MaxSpanDays = 120;

    /// <summary>R3: the stage of an order that still occupies the floor (measure or production).</summary>
    public static bool IsOnFloor(int stage) => stage is 0 or 1;

    /// <summary>R3: the progress of an order, <c>round(min(stage, 5) / 5 * 100)</c>.</summary>
    public static int Progress(int stage) => Math.Min(Math.Max(stage, 0), 5) * 20;

    /// <summary>R2: the doors a day the whole line can finish. Every door passes every active station, so the slowest one decides; none active is 0.</summary>
    public static int DailyCapacity(IEnumerable<PlannerStation> stations)
    {
        var active = stations.Where(s => s.Active).ToList();
        return active.Count == 0 ? 0 : active.Min(s => s.DoorsPerDay);
    }

    /// <summary>R4: spreads the doors of an order evenly over the working days from today to its due date (all on the first day when it is late). The span has at most 120 days.</summary>
    public static IReadOnlyDictionary<DateOnly, double> OrderDailyDoors(PlannerOrder order, DateOnly today, WorkCalendar calendar)
    {
        var start = calendar.FirstWorkDay(today);
        var span = new List<DateOnly> { start };
        if (order.DueDate > start)
        {
            var n = Math.Min(MaxSpanDays, order.DueDate.DayNumber - start.DayNumber);
            var day = start;
            for (var i = 0; i < n; i++)
            {
                day = calendar.AddWorkDays(day, 1);
                if (day > order.DueDate)
                {
                    break;
                }

                span.Add(day);
            }
        }

        var per = (double)order.Doors / span.Count;
        return span.ToDictionary(d => d, _ => per);
    }

    /// <summary>R4: the doors planned per station and day against the capacity, for <paramref name="days"/>. <paramref name="orders"/> are the orders on the floor.</summary>
    public static IReadOnlyList<StationLoadRow> StationLoad(
        IReadOnlyCollection<PlannerOrder> orders, IReadOnlyList<PlannerStation> stations, IReadOnlyList<DateOnly> days, DateOnly today, WorkCalendar calendar)
    {
        var planned = new Dictionary<DateOnly, double>();
        foreach (var order in orders)
        {
            foreach (var (day, doors) in OrderDailyDoors(order, today, calendar))
            {
                planned[day] = planned.GetValueOrDefault(day) + doors;
            }
        }

        return
        [
            .. stations.Select(station => new StationLoadRow(
                station.Id,
                [
                    .. days.Select(date =>
                    {
                        var p = station.Active ? RoundHalfUp(planned.GetValueOrDefault(date) * 10) / 10 : 0d;
                        var capacity = station.Active ? station.DoorsPerDay : 0;
                        var pct = capacity > 0 ? Math.Min(100, (int)RoundHalfUp(p / capacity * 100)) : p > 0 ? 100 : 0;
                        // .NET 11 converts double to decimal exactly (0.3d -> 0.2999...), so round again on the decimal side.
                        return new DayLoad(date, Math.Round((decimal)p, 1, MidpointRounding.AwayFromZero), capacity, p > capacity, pct);
                    }),
                ])),
        ];
    }

    /// <summary>R5: the orders by due date then number, run one after the other through the slowest station; the estimate of each is the working day its last door leaves the line.</summary>
    public static IReadOnlyList<QueueEntry> Queue(IEnumerable<PlannerOrder> orders, IEnumerable<PlannerStation> stations, DateOnly today, WorkCalendar calendar)
    {
        var capacity = DailyCapacity(stations);
        var first = calendar.FirstWorkDay(today);
        var cumulative = 0;
        var result = new List<QueueEntry>();
        foreach (var order in orders.OrderBy(o => o.DueDate).ThenBy(o => o.No, StringComparer.Ordinal))
        {
            var startDay = capacity > 0 ? cumulative / capacity : 0;
            cumulative += order.Doors;
            var endDay = capacity > 0 ? Math.Max(0, ((cumulative + capacity - 1) / capacity) - 1) : 0;
            var startDate = startDay == 0 ? first : calendar.AddWorkDays(first, startDay);
            var etaDate = endDay == 0 ? first : calendar.AddWorkDays(first, endDay);
            result.Add(new QueueEntry(order.Id, order.No, order.Doors, order.DueDate, startDate, etaDate, Math.Max(0, etaDate.DayNumber - order.DueDate.DayNumber), Progress(order.Stage), order.Stage));
        }

        return result;
    }

    /// <summary>JavaScript <c>Math.round</c> for the non-negative values here: halves go up.</summary>
    private static double RoundHalfUp(double value) => Math.Floor(value + 0.5);
}
