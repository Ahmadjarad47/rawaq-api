using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.IssueInvoice;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.IssueInvoice;

internal sealed class IssueInvoiceEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders/{id:guid}/invoice", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new IssueInvoiceCommand(id, version), ct)).ToETagResult(http.Response, r => r.Version))
            .RequireAuthorization(Permissions.AccountingCreate)
            .WithTags(SalesTags.Orders)
            .WithSummary("إصدار فاتورة الطلب (accounting.create، If-Match للطلب): يثبّت الرقم INV-YYYY-NNNNN مرة واحدة")
            .WithDescription("الرد {invoiceNo, invoicedAt} مع ETag الجديد. نفس الطلب مرة تانية يرجّع نفس الرقم (200). الملغي 409 Order.Cancelled، بدون بنود أو مجموعه صفر 409 Invoice.Empty. نشاط order وإشعار orders/updated.");
}
