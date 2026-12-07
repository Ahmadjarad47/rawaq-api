using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Operations.Inspections.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Inspections.Queries.GetInspections;

internal sealed class GetInspectionsQueryHandler(IApplicationDbContext db, IMasterDataReader masterData, ICacheService cache) : IQueryHandler<GetInspectionsQuery, PagedList<InspectionListItem>>
{
    public async ValueTask<Result<PagedList<InspectionListItem>>> Handle(GetInspectionsQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var key = CacheKeys.For(
            "operations",
            "inspections:list",
            ("order", query.OrderId),
            ("outcome", query.Outcome),
            ("from", query.From),
            ("to", query.To),
            ("page", request.Page),
            ("size", request.Take),
            ("include", query.IncludeResults));
        return await cache.GetOrSetAsync(key, token => LoadAsync(query, request, token), query.IncludeResults ? ["inspections", "orders", "customers", "master-data"] : ["inspections", "orders", "customers"], TimeSpan.FromMinutes(5), cancellationToken);
    }

    private async Task<PagedList<InspectionListItem>> LoadAsync(GetInspectionsQuery query, PageRequest request, CancellationToken cancellationToken)
    {
        var inspections = db.Inspections.AsNoTracking();
        if (query.OrderId is { } orderId)
        {
            inspections = inspections.Where(i => i.OrderId == orderId);
        }

        if (!string.IsNullOrEmpty(query.Outcome))
        {
            var outcome = Enum.GetValues<InspectionOutcome>().Single(o => string.Equals(o.ToString(), query.Outcome, StringComparison.OrdinalIgnoreCase));
            inspections = inspections.Where(i => i.Outcome == outcome);
        }

        if (query.From is { } from)
        {
            inspections = inspections.Where(i => i.InspectionDate >= from);
        }

        if (query.To is { } to)
        {
            inspections = inspections.Where(i => i.InspectionDate <= to);
        }

        var total = await inspections.CountAsync(cancellationToken);
        var items = await (from i in inspections.OrderByDescending(i => i.InspectionDate).ThenByDescending(i => i.Id).Skip(request.Skip).Take(request.Take)
                           join o in db.Orders.AsNoTracking() on i.OrderId equals o.Id
                           join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                           orderby i.InspectionDate descending, i.Id descending
                           select new InspectionListItem(
                               i.Id, i.OrderId, o.No, c.Name, i.InspectionDate, i.Inspector, i.Outcome, i.DefectsCount, i.StageBefore, i.StageAfter, i.Notes, i.Version))
            .ToListAsync(cancellationToken);
        if (query.IncludeResults && items.Count > 0)
        {
            var results = await InspectionReader.ResultsAsync(db, masterData, items.ConvertAll(i => i.Id), cancellationToken);
            items = [.. items.Select(i => i with { Results = results.GetValueOrDefault(i.Id, []) })];
        }

        return new PagedList<InspectionListItem>(items, Math.Max(request.Page, 1), request.Take, total);
    }
}
