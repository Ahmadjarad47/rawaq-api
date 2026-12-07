using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockMoves.Queries.GetStockMoves;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockMoves.GetStockMoves;

internal sealed class GetStockMovesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stock-moves", async (
                Guid? itemId, string? @ref, string? source, DateOnly? from, DateOnly? to, string? after, int? limit, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStockMovesQuery(itemId, @ref, source, from, to, after, limit), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.StockView)
            .WithTags(InventoryTags.StockMoves)
            .WithSummary("دفتر الحركات من الأحدث بمؤشر keyset (stock.view): itemId، ref، source: manual|opening|voucher-issue|voucher-cancel|po-receive، from وto (أيام الكويت)، after، limit (50 افتراضياً، 200 كحد أعلى)")
            .WithDescription("{ items, nextCursor, hasMore }. كل حركة: id, itemId, itemName, unit, kind, qty, delta, balanceAfter, date, at, ref, note, source, sourceId, createdBy. مؤشر مشوّه ← 400 Paging.InvalidCursor.");
}
