using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Inventory.StockItems.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.ExportStockItems;

/// <summary>The stock list as a CSV (UTF-8 with BOM), with the same filters and sorting as the list, at most 50,000 rows. Not cached.</summary>
public sealed record ExportStockItemsQuery(StockFilter Filter, string? Format = null) : IQuery<ExportFile>, IStockFilterQuery;
