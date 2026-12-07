using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// <see cref="ICustomerOrderStats"/> over <c>sales.orders</c> (spec 04 R5, spec 06 section 4.1): one <c>GROUP BY customer_id</c> that the customer list joins, so
/// sorting by the totals stays in SQL. Every order is counted; the money of cancelled orders is left out of the total and the paid amount.
/// </summary>
internal sealed class CustomerOrderStats(IApplicationDbContext db) : ICustomerOrderStats
{
    public IQueryable<CustomerOrderTotals> Totals() =>
        db.Orders.AsNoTracking().GroupBy(o => o.CustomerId).Select(g => new CustomerOrderTotals
        {
            CustomerId = g.Key,
            Orders = g.Count(),
            Total = g.Where(o => o.Status != OrderStatus.Cancelled).Sum(o => o.Total),
            Paid = g.Where(o => o.Status != OrderStatus.Cancelled).Sum(o => o.Paid),
        });
}
