using Mediator;
using Rawaq.Api.Endpoints.Inventory.StockItems.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Commands.UpdateStockItem;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.UpdateStockItem;

internal sealed class UpdateStockItemEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("stock/{id:guid}", async (Guid id, StockItemRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(
                            new UpdateStockItemCommand(
                                id, r.Name ?? string.Empty, r.Category ?? string.Empty, r.Unit ?? string.Empty, r.MinQty, r.Cost, r.Supplier, r.MaterialKey, r.Active, r.LeadDays, r.Qty is not null || r.OpeningQty is not null, version),
                            ct))
                        .ToETagResult(http.Response, i => i.Version))
            .RequireAuthorization(Permissions.StockEdit)
            .WithTags(InventoryTags.Stock)
            .WithSummary("تعديل بيانات صنف (stock.edit، If-Match): بدون الكمية")
            .WithDescription("qty أو openingQty ← 400 StockItem.QtyNotEditable (الكمية بحركة فقط). الفئة والمفتاح كما في الإنشاء.");
}
