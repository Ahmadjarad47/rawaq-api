using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Csv;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.ExportStockItems;

internal sealed class ExportStockItemsQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<ExportStockItemsQuery, CsvFile>
{
    private const int MaxRows = 50_000;

    private static readonly string[] Header = ["name", "category", "unit", "qty", "min", "level", "cost", "value", "supplier", "active"];

    public async ValueTask<Result<CsvFile>> Handle(ExportStockItemsQuery query, CancellationToken cancellationToken)
    {
        var items = (await StockQueries.Items(db, query.Filter).Take(MaxRows).ToListAsync(cancellationToken)).Select(StockItemResponse.From);
        var rows = items.Select(i => (IReadOnlyList<string?>)
        [
            i.Name,
            i.Category,
            i.Unit,
            Number(i.Qty),
            Number(i.MinQty),
            i.Level,
            Number(i.Cost),
            Number(i.Value),
            i.Supplier,
            i.Active ? "yes" : "no",
        ]);
        return CsvBuilder.Build($"stock-{clock.Today:yyyy-MM-dd}.csv", Header, rows);
    }

    private static string Number(decimal value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
