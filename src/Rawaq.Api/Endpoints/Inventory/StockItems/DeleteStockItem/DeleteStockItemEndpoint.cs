using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Commands.DeleteStockItem;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.DeleteStockItem;

internal sealed class DeleteStockItemEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("stock/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteStockItemCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.StockDelete)
            .WithTags(InventoryTags.Stock)
            .WithSummary("حذف صنف غير مستخدم (stock.delete، If-Match)")
            .WithDescription("المستخدم (حركات أو أسطر سندات أو أوامر شراء أو بنود BOM) ← 409 StockItem.InUse مع usage[{source,n}]: عطّله بدلاً من ذلك.");
}
