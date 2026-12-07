using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.CancelPurchaseOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.CancelPurchaseOrder;

internal sealed class CancelPurchaseOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("purchase-orders/{id:guid}/cancel", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new CancelPurchaseOrderCommand(id, version), ct)).ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.PurchasingEdit)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("إلغاء أمر شراء (purchasing.edit، If-Match): draft أو sent ← cancelled")
            .WithDescription("المستلم أو الملغى ← 409 PurchaseOrder.InvalidTransition. نشاط stock.");
}
