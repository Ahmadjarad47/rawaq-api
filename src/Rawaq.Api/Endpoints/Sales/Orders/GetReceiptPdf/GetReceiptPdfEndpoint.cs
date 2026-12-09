using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Queries.GetReceiptPdf;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.GetReceiptPdf;

internal sealed class GetReceiptPdfEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("orders/{id:guid}/payments/{paymentId:guid}/receipt.pdf", async (Guid id, Guid paymentId, string? lang, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetReceiptPdfQuery(id, paymentId, lang), ct)).ToPdfResult())
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Orders)
            .WithSummary("إيصال قبض PDF لدفعة (orders.view): lang=ar|en، inline، RCT-YYYY-NNNNN.pdf")
            .WithDescription("المبلغ بالأرقام وبالكلمات. دفعة مش تابعة للطلب 404 Order.PaymentNotFound.");
}
