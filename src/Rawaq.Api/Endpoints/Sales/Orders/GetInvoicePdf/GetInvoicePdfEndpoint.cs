using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Queries.GetInvoicePdf;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.GetInvoicePdf;

internal sealed class GetInvoicePdfEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders/{id:guid}/invoice.pdf", async (Guid id, string? lang, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetInvoicePdfQuery(id, lang), ct)).ToPdfResult())
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Orders)
            .WithSummary("فاتورة الطلب PDF (orders.view): lang=ar|en، inline")
            .WithDescription("قبل الإصدار فاتورة مبدئية بدون رقم (proforma-ORD-….pdf)، بعده INV-YYYY-NNNNN.pdf، وطلب ملغى له فاتورة صادرة يطلع بختم ملغاة. lang غير ar/en 400 Document.InvalidLang.");
}
