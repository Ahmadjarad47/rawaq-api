using Mediator;
using Rawaq.Api.Endpoints.Sales.Contractors.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Contractors.Queries.CheckPrices;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Contractors.CheckPrices;

internal sealed class CheckPricesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("customers/{id:guid}/price-check", async (Guid id, PriceCheckRequest r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CheckPricesQuery(id, r.Lines), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Contractors)
            .WithSummary("سعر الأبواب لعميل (orders.view): سعر ثابت ثم خصم عام ثم سعر الكتالوج، بمعامل المقاس (قراءة فقط)")
            .WithDescription("حتى 100 سطر { productId, width, height, qty, accessoryIds? } ← { lines: [{ productId, basePrice, priceSource: fixed|discount|catalog, unitPrice, accessoriesPerDoor, lineTotal }], total }. الإكسسوارات بدون خصم. السعر اقتراح فقط: الطلب بيقبل unitPrice من الأدمن.");
}
