using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>Source <c>orders</c> for a product delete (spec 03 R6): the number of different orders that have a line of the product (index on <c>product_id</c>).</summary>
internal sealed class OrderItemsPerProductCounter(IApplicationDbContext db) : IUsageCounter<Product>
{
    public string Source => "orders";

    public Task<int> CountAsync(Product target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Set<OrderItem>().Where(i => i.ProductId == id).Select(i => i.OrderId).Distinct().CountAsync(cancellationToken);
    }
}
