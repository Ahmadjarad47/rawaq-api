using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>Source <c>orders</c> for a customer delete (spec 04 R4): every order counts, cancelled ones too. Served by the index on (customer_id, order_date).</summary>
internal sealed class OrdersPerCustomerCounter(IApplicationDbContext db) : IUsageCounter<Customer>
{
    public string Source => "orders";

    public Task<int> CountAsync(Customer target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Orders.CountAsync(o => o.CustomerId == id, cancellationToken);
    }
}
