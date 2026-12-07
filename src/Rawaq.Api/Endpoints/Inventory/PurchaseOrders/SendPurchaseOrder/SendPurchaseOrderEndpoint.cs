using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.SendPurchaseOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.SendPurchaseOrder;

internal sealed class SendPurchaseOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("purchase-orders/{id:guid}/send", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new SendPurchaseOrderCommand(id, version), ct)).ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.PurchasingApprove)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("إرسال أمر شراء للمورد (purchasing.approve، If-Match): draft ← sent")
            .WithDescription("بلا مورد 422 PurchaseOrder.SupplierRequired، بلا أسطر 422 PurchaseOrder.NoLines، غير المسودة 409 PurchaseOrder.InvalidTransition. نشاط stock.");
}
