using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.DeletePurchaseOrder;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.DeletePurchaseOrder;

internal sealed class DeletePurchaseOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("purchase-orders/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeletePurchaseOrderCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.PurchasingDelete)
            .WithTags(InventoryTags.PurchaseOrders)
            .WithSummary("حذف أمر شراء مسودة أو ملغى (purchasing.delete، If-Match)")
            .WithDescription("المُرسل أو المستلم ← 409 PurchaseOrder.NotDeletable.");
}
