using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderById;

internal sealed class GetPurchaseOrderByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetPurchaseOrderByIdQuery, PoResponse>
{
    public async ValueTask<Result<PoResponse>> Handle(GetPurchaseOrderByIdQuery query, CancellationToken cancellationToken)
    {
        var order = await PoReader.LoadAsync(db, query.Id, cancellationToken);
        return order is null ? PurchaseOrderErrors.NotFound : order;
    }
}
