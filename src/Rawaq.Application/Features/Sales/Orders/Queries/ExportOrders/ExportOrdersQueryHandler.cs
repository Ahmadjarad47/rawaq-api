using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.ExportOrders;

internal sealed class ExportOrdersQueryHandler(IApplicationDbContext db, IClock clock, ExportFileBuilder files) : IQueryHandler<ExportOrdersQuery, ExportFile>
{
    private const int MaxRows = 50_000;

    private static readonly ExportColumn[] Columns =
    [
        new("id", "رقم الطلب", ExportColumnType.Text),
        new("customer", "العميل", ExportColumnType.Text),
        new("site", "الموقع", ExportColumnType.Text),
        new("status", "الحالة", ExportColumnType.Status),
        new("stage", "المرحلة", ExportColumnType.Status),
        new("created", "تاريخ الطلب", ExportColumnType.Date),
        new("due", "الاستحقاق", ExportColumnType.Date),
        new("doors", "الأبواب", ExportColumnType.Count, Total: true),
        new("total", "المجموع", ExportColumnType.Money, Total: true),
        new("paid", "المدفوع", ExportColumnType.Money, Total: true),
        new("remaining", "المتبقي", ExportColumnType.Money, Total: true),
    ];

    public async ValueTask<Result<ExportFile>> Handle(ExportOrdersQuery query, CancellationToken cancellationToken)
    {
        if (ExportFormats.Parse(query.Format) is not { IsSuccess: true } format)
        {
            return ExportErrors.InvalidFormat;
        }

        var today = clock.Today;
        var items = (await OrderQueries.Rows(db, query.Filter, today).Take(MaxRows).ToListAsync(cancellationToken)).Select(r => r.ToItem(today));
        var rows = items.Select(o => (IReadOnlyList<object?>)
        [
            o.No,
            o.CustomerName,
            o.Site,
            OrderExportLabels.Status(o.StatusKey),
            OrderExportLabels.Stage(o.Stage),
            o.OrderDate,
            o.DueDate,
            o.DoorCount,
            o.Total,
            o.Paid,
            o.Due,
        ]).ToList();

        var f = query.Filter;
        var filters = ExportFilters.Describe(
            ("الحالة", f.Status is "all" ? null : f.Status),
            ("الدفع", f.Pay),
            ("المرحلة", f.Stage?.ToString(CultureInfo.InvariantCulture)),
            ("من", f.From?.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture)),
            ("إلى", f.To?.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture)),
            ("بحث", f.Q));
        return await files.BuildAsync(format.Value, $"orders-{today:yyyy-MM-dd}", new ExportTable("تقرير الطلبات", filters, Columns, rows), cancellationToken);
    }
}
