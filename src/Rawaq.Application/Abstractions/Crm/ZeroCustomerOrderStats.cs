using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Application.Abstractions.Crm;

/// <summary>The default <see cref="ICustomerOrderStats"/> before the orders part: every customer has no orders.</summary>
internal sealed class ZeroCustomerOrderStats(IApplicationDbContext db) : ICustomerOrderStats
{
    public IQueryable<CustomerOrderTotals> Totals() => db.Customers.Select(c => new CustomerOrderTotals { CustomerId = c.Id, Orders = 0, Total = 0m, Paid = 0m });
}
