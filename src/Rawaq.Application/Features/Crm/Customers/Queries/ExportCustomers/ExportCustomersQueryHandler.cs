using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Queries.ExportCustomers;

internal sealed class ExportCustomersQueryHandler(IApplicationDbContext db, ICustomerOrderStats stats, IClock clock, ExportFileBuilder files)
    : IQueryHandler<ExportCustomersQuery, ExportFile>
{
    private const int MaxRows = 50_000;

    private static readonly ExportColumn[] Columns =
    [
        new("name", "الاسم", ExportColumnType.Text),
        new("type", "النوع", ExportColumnType.Text),
        new("phone", "الهاتف", ExportColumnType.Text),
        new("email", "البريد الإلكتروني", ExportColumnType.Text),
        new("city", "المدينة", ExportColumnType.Text),
        new("status", "الحالة", ExportColumnType.Status),
        new("orders", "الطلبات", ExportColumnType.Count, Total: true),
        new("total", "المجموع", ExportColumnType.Money, Total: true),
        new("paid", "المدفوع", ExportColumnType.Money, Total: true),
        new("outstanding", "المستحق", ExportColumnType.Money, Total: true),
    ];

    public async ValueTask<Result<ExportFile>> Handle(ExportCustomersQuery query, CancellationToken cancellationToken)
    {
        if (ExportFormats.Parse(query.Format) is not { IsSuccess: true } format)
        {
            return ExportErrors.InvalidFormat;
        }

        var items = await CustomerQueries.Sorted(CustomerQueries.WithStats(CustomerQueries.Filtered(db, query.Filter), stats), query.Filter.Sort)
            .ToItems()
            .Take(MaxRows)
            .ToListAsync(cancellationToken);

        var rows = items.Select(c => (IReadOnlyList<object?>)
        [
            c.Name,
            c.Type,
            c.Phone,
            c.Email,
            c.City,
            c.Status == CustomerStatus.Active ? new ExportStatus("active", "نشط", ExportTone.Ok) : new ExportStatus("inactive", "غير نشط", ExportTone.Neutral),
            c.Orders,
            c.Total,
            c.Paid,
            c.Outstanding,
        ]).ToList();

        var f = query.Filter;
        var filters = ExportFilters.Describe(("الحالة", f.Status is "all" ? null : f.Status), ("النوع", f.Type), ("بحث", f.Q));
        return await files.BuildAsync(format.Value, $"customers-{clock.Today:yyyy-MM-dd}", new ExportTable("تقرير العملاء", filters, Columns, rows), cancellationToken);
    }
}
