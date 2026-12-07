using Mediator;
using Rawaq.Api.Endpoints.Inventory.PurchaseOrders.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.CreatePurchaseOrder;

internal sealed class CreatePurchaseOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("purchase-orders", async (PurchaseOrderRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreatePurchaseOrderCommand(r.Supplier, r.Date, r.ExpectedDate, r.Notes, r.Lines), ct))
                    .ToCreatedETagResult(response, p => p.Version, p => "/api/v1/purchase-orders/" + p.Id))
            .RequireAuthorization(Permissions.PurchasingCreate)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("إنشاء أمر شراء مسودة (purchasing.create): الرقم PO-NNNN، المورد قد يكون فارغاً حتى الإرسال، الأسطر قد تكون فارغة")
            .WithDescription("expectedDate لا يسبق date (400 PurchaseOrder.DateInvalid)، الصنف المكرر 400 PurchaseOrder.DuplicateItem، صنف غير موجود 422 PurchaseOrder.ItemNotFound.");
}
