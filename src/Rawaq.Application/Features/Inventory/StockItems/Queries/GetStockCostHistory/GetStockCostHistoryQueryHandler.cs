using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockCostHistory;

internal sealed class GetStockCostHistoryQueryHandler(IApplicationDbContext db) : IQueryHandler<GetStockCostHistoryQuery, PagedList<CostHistoryRow>>
{
    public async ValueTask<Result<PagedList<CostHistoryRow>>> Handle(GetStockCostHistoryQuery query, CancellationToken cancellationToken)
    {
        if (!await db.StockItems.AsNoTracking().AnyAsync(i => i.Id == query.Id, cancellationToken))
        {
            return StockItemErrors.NotFound;
        }

        var request = new PageRequest(query.Page, query.PageSize);
        var changes = db.CostChanges.AsNoTracking().Where(c => c.StockItemId == query.Id);
        var total = await changes.CountAsync(cancellationToken);
        var page = await changes
            .OrderByDescending(c => c.ChangedAt).ThenByDescending(c => c.Id)
            .Skip(request.Skip).Take(request.Take)
            .GroupJoin(db.Users.AsNoTracking(), c => c.ChangedBy, u => u.Id, (c, users) => new { Change = c, Users = users })
            .SelectMany(x => x.Users.DefaultIfEmpty(), (x, u) => new { x.Change, UserName = u == null ? null : u.Name })
            .ToListAsync(cancellationToken);
        var rows = page
            .OrderByDescending(x => x.Change.ChangedAt).ThenByDescending(x => x.Change.Id)
            .Select(x => new CostHistoryRow(x.Change.OldCost, x.Change.NewCost, x.Change.ChangePct, CostChangeText.Of(x.Change.Source), x.Change.SourceRef, x.Change.ChangedAt, x.UserName))
            .ToList();
        return new PagedList<CostHistoryRow>(rows, Math.Max(request.Page, 1), request.Take, total);
    }
}
