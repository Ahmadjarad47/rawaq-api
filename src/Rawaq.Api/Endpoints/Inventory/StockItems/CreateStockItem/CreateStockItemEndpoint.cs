using Mediator;
using Rawaq.Api.Endpoints.Inventory.StockItems.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Commands.CreateStockItem;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.CreateStockItem;

internal sealed class CreateStockItemEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("stock", async (StockItemRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(
                        new CreateStockItemCommand(r.Name ?? string.Empty, r.Category ?? string.Empty, r.Unit ?? string.Empty, r.MinQty, r.Cost, r.Supplier, r.MaterialKey, r.Active, r.LeadDays, r.OpeningQty, r.Qty is not null),
                        ct))
                    .ToCreatedETagResult(response, i => i.Version, i => "/api/v1/stock/" + i.Id))
            .RequireAuthorization(Permissions.StockCreate)
            .WithTags(InventoryTags.Stock)
            .WithSummary("إنشاء صنف مخزون (stock.create): الرصيد 0 أو openingQty (حركة adjust بمصدر opening ومرجع OPEN)")
            .WithDescription("qty ← 400 StockItem.QtyNotEditable. الفئة من stock-category فعّالة (422 StockItem.UnknownCategory / InactiveCategory)، materialKey فريد (409 StockItem.MaterialKeyTaken).");
}
