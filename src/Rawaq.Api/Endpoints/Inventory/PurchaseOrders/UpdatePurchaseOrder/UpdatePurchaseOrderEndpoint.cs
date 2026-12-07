using Mediator;
using Rawaq.Api.Endpoints.Inventory.PurchaseOrders.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.UpdatePurchaseOrder;

internal sealed class UpdatePurchaseOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("purchase-orders/{id:guid}", async (Guid id, PurchaseOrderRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdatePurchaseOrderCommand(id, r.Supplier, r.Date, r.ExpectedDate, r.Notes, r.Lines, version), ct)).ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.PurchasingEdit)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("تعديل مسودة أمر شراء (purchasing.edit، If-Match)")
            .WithDescription("غير المسودة ← 409 PurchaseOrder.NotEditable.");
}
