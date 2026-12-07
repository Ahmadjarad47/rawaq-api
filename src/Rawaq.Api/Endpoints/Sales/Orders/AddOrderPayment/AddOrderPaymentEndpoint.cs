using Mediator;
using Rawaq.Api.Endpoints.Sales.Orders.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.AddOrderPayment;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.AddOrderPayment;

internal sealed class AddOrderPaymentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders/{id:guid}/payments", async (Guid id, OrderPaymentRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new AddOrderPaymentCommand(id, r.Amount, r.PaidOn, r.Method, r.Note, version), ct))
                        .ToCreatedETagResult(http.Response, o => o.Version, o => "/api/v1/orders/" + o.Id))
            .RequireAuthorization(Permissions.AccountingCreate)
            .WithTags(SalesTags.Orders)
            .WithSummary("إضافة دفعة (accounting.create، If-Match للطلب): amount وpaidOn وmethod: cash|knet|transfer|cheque، note اختياري")
            .WithDescription("الملغي 409 Order.PaymentOnCancelled، المبلغ فوق المتبقي 422 Order.PaymentExceedsDue (max بالرد)، تاريخ بالمستقبل 422 Order.PaymentInFuture. نشاط payment.");
}
