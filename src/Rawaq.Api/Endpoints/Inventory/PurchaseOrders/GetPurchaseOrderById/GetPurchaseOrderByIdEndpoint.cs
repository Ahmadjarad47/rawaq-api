using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.GetPurchaseOrderById;

internal sealed class GetPurchaseOrderByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("purchase-orders/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetPurchaseOrderByIdQuery(id), ct)).ToETagResult(response, p => p.Version))
            .RequireAuthorization(Permissions.PurchasingView)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("أمر شراء واحد مع أسطره (purchasing.view، ETag)")
            .WithDescription("id, no, supplier, date, expectedDate, status, notes, total, lines[{itemId,itemName,unit,qty,unitCost,lineTotal}], sentAt, receivedAt, cancelledAt, createdAt, version.");
}
