using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Commands.ConvertQuote;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.ConvertQuote;

internal sealed class ConvertQuoteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("quotes/{id:guid}/convert", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ConvertQuoteCommand(id, version), ct)).ToETagResult(http.Response, r => r.QuoteVersion))
            .RequireAuthorization(Permissions.OrdersCreate)
            .WithTags(SalesTags.Quotes)
            .WithSummary("تحويل عرض السعر إلى طلب (orders.create، If-Match للعرض): يطابق العميل بالهاتف أو ينشئه individual، ويُنشئ الطلب ويُحوِّل العرض")
            .WithDescription("200: { quoteId, quoteNo, orderId, orderNo, customerId, customerCreated, wasExpired, quoteVersion } (wasExpired تحذير: العرض كان منتهياً والتحويل مسموح، ويُمسح موعد المتابعة) مع ETag العرض الجديد. المحوَّل من قبل 409 Quote.AlreadyConverted، بدون أسطر 422 Quote.NoLines، منتج محذوف 422 Quote.ProductMissing.");
}
