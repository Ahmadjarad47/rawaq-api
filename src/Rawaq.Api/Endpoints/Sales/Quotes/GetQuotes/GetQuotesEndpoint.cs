using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Application.Features.Sales.Quotes.Queries.GetQuotes;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.GetQuotes;

internal sealed class GetQuotesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("quotes", async (
                string? status, string? source, string? q, DateOnly? from, DateOnly? to, string? sort, string? followUp, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetQuotesQuery(new QuoteFilter(status, source, q, from, to, sort, followUp), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QuotesView)
            .WithTags(SalesTags.Quotes)
            .WithSummary("قائمة عروض الأسعار (quotes.view). status: new|contacted|converted|lost|all، source، q (الرقم والاسم والهاتف)، from وto (تاريخ الإنشاء)، sort: newest|total|eta، followUp: due|expiring|expired|none (المفتوحة فقط، الأقدم موعداً أولاً)")
            .WithDescription("كل صف: id, no, customerName, phone, city, source, doorCount, total, eta, status, createdAt, orderId, validUntil, followUpAt, lastContactAt, expired, lostReason, remindersSent, version. البحث q لا يُخزَّن بالكاش.");
}
