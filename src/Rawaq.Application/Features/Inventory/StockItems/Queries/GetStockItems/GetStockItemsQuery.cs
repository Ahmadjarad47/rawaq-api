using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Inventory.StockItems.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockItems;

/// <summary>A page of stock items (spec 07 section 5). Cached 5 minutes under the tag <c>stock</c>; the free-text filter <c>Q</c> is not cached (unbounded keys).</summary>
public sealed record GetStockItemsQuery(StockFilter Filter, int Page, int PageSize) : IQuery<PagedList<StockItemResponse>>, IStockFilterQuery;
