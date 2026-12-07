using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Production.Common;

/// <summary>What the load and the queue read (spec 08 section 5): the orders on the floor, the stations and the working calendar, each in one small query.</summary>
internal static class ProductionFloor
{
    /// <summary>R3: active orders at stage 0 or 1 with the customer name (one projected query on the partial index of part 06). Sorted by due date then number.</summary>
    public static async Task<IReadOnlyList<FloorOrder>> OrdersAsync(IApplicationDbContext db, CancellationToken cancellationToken)
    {
        var rows = await (from o in db.Orders.AsNoTracking()
                          where (o.Status == OrderStatus.Pending || o.Status == OrderStatus.InProgress) && (o.Stage == 0 || o.Stage == 1)
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          orderby o.DueDate, o.No
                          select new FloorOrder(o.Id, o.No, c.Name, o.DoorCount, o.DueDate, o.Stage))
            .ToListAsync(cancellationToken);
        return rows;
    }

    public static async Task<IReadOnlyList<Station>> StationsAsync(IApplicationDbContext db, CancellationToken cancellationToken) =>
        await db.Stations.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync(cancellationToken);

    /// <summary>R1: the calendar of the working days in the settings (cached with the master data).</summary>
    public static async Task<WorkCalendar> CalendarAsync(IMasterDataReader reader, CancellationToken cancellationToken) =>
        new((await reader.GetSettingsAsync(cancellationToken)).Production.WorkingDays);

    public static IReadOnlyList<PlannerStation> Planner(IEnumerable<Station> stations) => [.. stations.Select(s => new PlannerStation(s.Id, s.Active, s.DoorsPerDay))];

    public static IReadOnlyList<PlannerOrder> Planner(IEnumerable<FloorOrder> orders) => [.. orders.Select(o => new PlannerOrder(o.Id, o.No, o.Doors, o.DueDate, o.Stage))];
}
