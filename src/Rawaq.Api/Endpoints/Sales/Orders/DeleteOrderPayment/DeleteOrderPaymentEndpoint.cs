using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Orders.Commands.DeleteOrderPayment;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Orders.DeleteOrderPayment;

internal sealed class DeleteOrderPaymentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("orders/{id:guid}/payments/{paymentId:guid}", async (Guid id, Guid paymentId, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteOrderPaymentCommand(id, paymentId, version), ct)).ToETagResult(http.Response, o => o.Version))
            .RequireAuthorization(Permissions.AccountingCreate)
            .WithTags(SalesTags.Orders)
            .WithSummary("حذف دفعة (accounting.create، If-Match للطلب): يرجع الطلب المحدّث، ومسموح على الملغي. دفعة غريبة 404 Order.PaymentNotFound");
}
