using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Common;

/// <summary>Source <c>door-units</c> for a product delete (spec 19 section 2.5): the door units made from the product (index <c>ix_door_units_product</c>).</summary>
internal sealed class DoorUnitsPerProductCounter(IApplicationDbContext db) : IUsageCounter<Product>
{
    public string Source => "door-units";

    public Task<int> CountAsync(Product target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.DoorUnits.CountAsync(u => u.ProductId == id, cancellationToken);
    }
}
