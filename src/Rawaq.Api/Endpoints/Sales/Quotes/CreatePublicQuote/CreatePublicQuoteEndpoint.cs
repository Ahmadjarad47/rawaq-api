using Mediator;
using Rawaq.Api.Endpoints.Sales.Quotes.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Commands.CreatePublicQuote;

namespace Rawaq.Api.Endpoints.Sales.Quotes.CreatePublicQuote;

internal sealed class CreatePublicQuoteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("public/quotes", async (PublicQuoteRequest r, ISender sender, CancellationToken ct) =>
            {
                var command = new CreatePublicQuoteCommand(
                    r.CustomerName, r.Phone, r.Email, r.City, r.Notes, r.Source, r.Eta, r.Lines ?? [], r.ClientTotal);
                var result = await sender.Send(command, ct);

                // 201 without Location: the anonymous visitor cannot read the quote back.
                return result.IsSuccess ? Results.Json(result.Value, statusCode: StatusCodes.Status201Created) : result.Error.ToProblem();
            })
            .AddEndpointFilter<BodySizeLimitFilter>()
            .AddEndpointFilter<HoneypotFilter>()
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(BodySizeLimitFilter.MaxBytes))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicWrite)
            .WithTags(SalesTags.PublicQuotes)
            .WithSummary("إرسال طلب عرض سعر من الموقع (مجهول، public-write، 32KB). الخادم يعيد حساب السعر ويتجاهل أي سعر من الطلب")
            .WithDescription("source: configurator (1 إلى 10 أسطر) أو contact (بدون أسطر ومع notes). السطر: productId, color, width, height, qty, accessoryIds (غائب = الافتراضية، [] = بدون). website فخ بوتات: إذا انملى 204 بدون حفظ.");
}
