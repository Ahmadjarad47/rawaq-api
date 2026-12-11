using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Inventory.StockItems.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockCostHistory;

/// <summary>R16 (part 23): the price history of one stock item, the newest change first (<c>StockItem.NotFound</c> for an unknown item). Not cached: it is one indexed read.</summary>
public sealed record GetStockCostHistoryQuery(Guid Id, int Page, int PageSize) : IQuery<PagedList<CostHistoryRow>>;
