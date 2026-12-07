using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Inventory.StockItems.Queries.GetStockSuppliers;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Inventory.StockItems.GetStockSuppliers;

internal sealed class GetStockSuppliersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("stock/suppliers", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetStockSuppliersQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.StockView)
            .WithTags(InventoryTags.Stock)
            .WithSummary("أسماء الموردين المميزة والمرتبة لأصناف المخزون (stock.view)")
            .WithDescription("مصفوفة نصوص. لا يوجد كيان مورد: الاسم نص حر على الصنف.");
}
