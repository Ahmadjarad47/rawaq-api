using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Csv;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Queries.ExportCustomers;

internal sealed class ExportCustomersQueryHandler(IApplicationDbContext db, ICustomerOrderStats stats, IClock clock)
    : IQueryHandler<ExportCustomersQuery, CsvFile>
{
    private const int MaxRows = 50_000;

    private static readonly string[] Header = ["name", "type", "phone", "email", "city", "status", "orders", "total", "paid", "outstanding"];

    public async ValueTask<Result<CsvFile>> Handle(ExportCustomersQuery query, CancellationToken cancellationToken)
    {
        var items = await CustomerQueries.Sorted(CustomerQueries.WithStats(CustomerQueries.Filtered(db, query.Filter), stats), query.Filter.Sort)
            .ToItems()
            .Take(MaxRows)
            .ToListAsync(cancellationToken);

        var rows = items.Select(c => (IReadOnlyList<string?>)
        [
            c.Name,
            c.Type,
            c.Phone,
            c.Email,
            c.City,
            c.Status == CustomerStatus.Active ? "active" : "inactive",
            c.Orders.ToString(CultureInfo.InvariantCulture),
            Money(c.Total),
            Money(c.Paid),
            Money(c.Outstanding),
        ]);
        return CsvBuilder.Build($"customers-{clock.Today:yyyy-MM-dd}.csv", Header, rows);
    }

    private static string Money(decimal amount) => amount.ToString("0.000", CultureInfo.InvariantCulture);
}
