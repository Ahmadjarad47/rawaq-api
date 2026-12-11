using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Insights.CostChanges.Common;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.CostChanges.Queries.GetCostChanges;

internal sealed class GetCostChangesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetCostChangesQuery, PagedList<CostChangeRow>>
{
    public async ValueTask<Result<PagedList<CostChangeRow>>> Handle(GetCostChangesQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var changes = db.CostChanges.AsNoTracking();
        if (query.From is { } from)
        {
            var start = KuwaitDays.StartOf(from);
            changes = changes.Where(c => c.ChangedAt >= start);
        }

        if (query.To is { } to)
        {
            var end = KuwaitDays.EndOf(to);
            changes = changes.Where(c => c.ChangedAt < end);
        }

        var total = await changes.CountAsync(cancellationToken);
        var page = await changes
            .OrderByDescending(c => c.ChangedAt).ThenByDescending(c => c.Id)
            .Skip(request.Skip).Take(request.Take)
            .Join(db.StockItems.AsNoTracking(), c => c.StockItemId, i => i.Id, (c, i) => new { Change = c, i.Name, i.Unit })
            .GroupJoin(db.Users.AsNoTracking(), x => x.Change.ChangedBy, u => u.Id, (x, users) => new { x.Change, x.Name, x.Unit, Users = users })
            .SelectMany(x => x.Users.DefaultIfEmpty(), (x, u) => new { x.Change, x.Name, x.Unit, UserName = u == null ? null : u.Name })
            .ToListAsync(cancellationToken);
        var rows = page
            .OrderByDescending(x => x.Change.ChangedAt).ThenByDescending(x => x.Change.Id)
            .Select(x => new CostChangeRow(
                x.Change.StockItemId, x.Name, x.Unit, x.Change.OldCost, x.Change.NewCost, x.Change.ChangePct, CostChangeText.Of(x.Change.Source), x.Change.SourceRef, x.Change.ChangedAt, x.UserName))
            .ToList();
        return new PagedList<CostChangeRow>(rows, Math.Max(request.Page, 1), request.Take, total);
    }
}
