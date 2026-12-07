using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockItemById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.GetStockItemById;

internal sealed class GetStockItemByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stock/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStockItemByIdQuery(id), ct)).ToETagResult(response, i => i.Version))
            .RequireAuthorization(Permissions.StockView)
            .WithTags(InventoryTags.Stock)
            .WithSummary("صنف مخزون واحد (stock.view، ETag)")
            .WithDescription("404 StockItem.NotFound. نفس شكل صنف القائمة.");
}
