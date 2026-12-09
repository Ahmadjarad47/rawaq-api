using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Inventory.StockItems.Queries.ExportStockItems;

internal sealed class ExportStockItemsQueryHandler(IApplicationDbContext db, IClock clock, ExportFileBuilder files) : IQueryHandler<ExportStockItemsQuery, ExportFile>
{
    private const int MaxRows = 50_000;

    private static readonly ExportColumn[] Columns =
    [
        new("name", "الصنف", ExportColumnType.Text),
        new("category", "الفئة", ExportColumnType.Text),
        new("unit", "الوحدة", ExportColumnType.Text),
        new("qty", "الكمية", ExportColumnType.Number),
        new("min", "الحد الأدنى", ExportColumnType.Number),
        new("level", "المستوى", ExportColumnType.Status),
        new("cost", "التكلفة", ExportColumnType.Number),
        new("value", "القيمة", ExportColumnType.Number, Total: true),
        new("supplier", "المورد", ExportColumnType.Text),
        new("active", "فعّال", ExportColumnType.Text),
    ];

    public async ValueTask<Result<ExportFile>> Handle(ExportStockItemsQuery query, CancellationToken cancellationToken)
    {
        if (ExportFormats.Parse(query.Format) is not { IsSuccess: true } format)
        {
            return ExportErrors.InvalidFormat;
        }

        var items = (await StockQueries.Items(db, query.Filter).Take(MaxRows).ToListAsync(cancellationToken)).Select(StockItemResponse.From);
        var rows = items.Select(i => (IReadOnlyList<object?>)
        [
            i.Name,
            i.Category,
            i.Unit,
            i.Qty,
            i.MinQty,
            Level(i.Level),
            i.Cost,
            i.Value,
            i.Supplier,
            i.Active ? "yes" : "no",
        ]).ToList();

        var f = query.Filter;
        var filters = ExportFilters.Describe(("المستوى", f.Level), ("الفئة", f.Category), ("المورد", f.Supplier), ("بحث", f.Q));
        return await files.BuildAsync(format.Value, $"stock-{clock.Today:yyyy-MM-dd}", new ExportTable("تقرير المخزون", filters, Columns, rows), cancellationToken);
    }

    private static ExportStatus Level(string level) => level switch
    {
        "ok" => new(level, "متوفر", ExportTone.Ok),
        "low" => new(level, "منخفض", ExportTone.Warn),
        "out" => new(level, "نافد", ExportTone.Bad),
        _ => new(level, level, ExportTone.Neutral),
    };
}
