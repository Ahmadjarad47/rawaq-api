using Mediator;
using Rawaq.Api.Endpoints.Inventory.StockMoves.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockMoves.Commands.PostStockMove;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockMoves.PostStockMove;

internal sealed class PostStockMoveEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("stock-moves", async (StockMoveRequest r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new PostStockMoveCommand(r.ItemId, r.Kind, r.Qty, r.Date, r.Ref, r.Note), ct))
                    .ToCreatedResult(m => "/api/v1/stock-moves?itemId=" + m.Item.Id))
            .RequireAuthorization(Permissions.StockEdit)
            .WithTags(InventoryTags.StockMoves)
            .WithSummary("ترحيل حركة يدوية (stock.edit): kind: in|out|adjust، qty (المستوى الجديد للجرد)، date (لا يتجاوز الغد)، ref وnote اختياريان. بدون If-Match: قفل صف الصنف يرتّب الحركات")
            .WithDescription("201 { move, item: { id, qty, level, version }, clamped }. out فوق الرصيد يُقصّ عند الصفر (clamped=true). الصنف المعطّل 422 StockItem.Inactive، كمية غير صالحة 400 StockMove.InvalidQty، تاريخ بعد الغد 400 StockMove.InvalidDate.");
}
