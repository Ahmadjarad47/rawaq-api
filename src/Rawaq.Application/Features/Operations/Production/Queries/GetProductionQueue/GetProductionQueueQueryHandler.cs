using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Production.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Production.Queries.GetProductionQueue;

internal sealed class GetProductionQueueQueryHandler(IApplicationDbContext db, IMasterDataReader masterData, ICacheService cache, IClock clock)
    : IQueryHandler<GetProductionQueueQuery, ProductionQueueResponse>
{
    public async ValueTask<Result<ProductionQueueResponse>> Handle(GetProductionQueueQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var key = CacheKeys.For("operations", "production:queue:" + today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        return await cache.GetOrSetAsync(key, token => LoadAsync(today, token), ["stations", "orders", "master-data"], TimeSpan.FromSeconds(60), cancellationToken);
    }

    private async Task<ProductionQueueResponse> LoadAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var calendar = await ProductionFloor.CalendarAsync(masterData, cancellationToken);
        var stations = ProductionFloor.Planner(await ProductionFloor.StationsAsync(db, cancellationToken));
        var orders = await ProductionFloor.OrdersAsync(db, cancellationToken);

        var customers = orders.ToDictionary(o => o.Id, o => o.CustomerName);
        var rows = ProductionPlanner.Queue(ProductionFloor.Planner(orders), stations, today, calendar);
        return new ProductionQueueResponse(
            ProductionPlanner.DailyCapacity(stations),
            calendar.FirstWorkDay(today),
            [.. rows.Select(r => new QueueRowResponse(r.OrderId, r.No, customers[r.OrderId], r.Doors, r.DueDate, r.StartDate, r.EtaDate, r.LateByDays, r.Progress, r.Stage))]);
    }
}
