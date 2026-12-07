using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Production.Common;
using Rawaq.Application.Features.Operations.Stations.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Production.Queries.GetProductionLoad;

/// <summary>One projected read of the orders on the floor, the stations and the settings, then the pure <see cref="ProductionPlanner"/> (spec 08 section 5).</summary>
internal sealed class GetProductionLoadQueryHandler(IApplicationDbContext db, IMasterDataReader masterData, ICacheService cache, IClock clock)
    : IQueryHandler<GetProductionLoadQuery, ProductionLoadResponse>
{
    public async ValueTask<Result<ProductionLoadResponse>> Handle(GetProductionLoadQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var from = query.From ?? today;
        var count = query.Days ?? GetProductionLoadQuery.DefaultDays;
        var key = CacheKeys.For("operations", "production:load:" + today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), ("from", from), ("days", count));
        return await cache.GetOrSetAsync(key, token => LoadAsync(from, count, today, token), ["stations", "orders", "master-data"], TimeSpan.FromSeconds(60), cancellationToken);
    }

    private async Task<ProductionLoadResponse> LoadAsync(DateOnly from, int count, DateOnly today, CancellationToken cancellationToken)
    {
        var calendar = await ProductionFloor.CalendarAsync(masterData, cancellationToken);
        var stations = await ProductionFloor.StationsAsync(db, cancellationToken);
        var orders = await ProductionFloor.OrdersAsync(db, cancellationToken);

        var days = calendar.WorkDays(from, count);
        var planner = ProductionFloor.Planner(stations);
        var load = ProductionPlanner.StationLoad(ProductionFloor.Planner(orders), planner, days, today, calendar);
        var byId = stations.ToDictionary(s => s.Id);
        return new ProductionLoadResponse(
            ProductionPlanner.DailyCapacity(planner),
            days,
            [.. load.Select(l => new StationLoadResponse(StationResponse.From(byId[l.StationId]), l.Days))]);
    }
}
