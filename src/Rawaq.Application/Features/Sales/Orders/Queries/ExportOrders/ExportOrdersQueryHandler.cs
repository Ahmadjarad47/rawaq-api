using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Csv;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.ExportOrders;

internal sealed class ExportOrdersQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<ExportOrdersQuery, CsvFile>
{
    private const int MaxRows = 50_000;

    private static readonly string[] Header = ["id", "customer", "site", "status", "stage", "created", "due", "doors", "total", "paid", "remaining"];

    public async ValueTask<Result<CsvFile>> Handle(ExportOrdersQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var items = (await OrderQueries.Rows(db, query.Filter, today).Take(MaxRows).ToListAsync(cancellationToken)).Select(r => r.ToItem(today));

        var rows = items.Select(o => (IReadOnlyList<string?>)
        [
            o.No,
            o.CustomerName,
            o.Site,
            o.StatusKey,
            o.StageKey,
            o.OrderDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            o.DueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            o.DoorCount.ToString(CultureInfo.InvariantCulture),
            Money(o.Total),
            Money(o.Paid),
            Money(o.Due),
        ]);
        return CsvBuilder.Build($"orders-{today:yyyy-MM-dd}.csv", Header, rows);
    }

    private static string Money(decimal amount) => amount.ToString("0.000", CultureInfo.InvariantCulture);
}
