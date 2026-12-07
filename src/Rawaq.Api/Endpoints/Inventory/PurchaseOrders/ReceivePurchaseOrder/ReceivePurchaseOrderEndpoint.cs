using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.ReceivePurchaseOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.ReceivePurchaseOrder;

internal sealed class ReceivePurchaseOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("purchase-orders/{id:guid}/receive", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ReceivePurchaseOrderCommand(id, version), ct)).ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.PurchasingEdit)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("استلام أمر شراء كاملاً (purchasing.edit، If-Match): sent ← received مع حركة in لكل سطر (ref = رقم الأمر)")
            .WithDescription("غير المُرسل ← 409 PurchaseOrder.InvalidTransition. لا يغيّر تكلفة الصنف. نشاط stock وأحداث purchase-orders وstock وstock-moves.");
}
