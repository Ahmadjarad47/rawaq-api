using Mediator;
using Rawaq.Api.Endpoints.Sales.Quotes.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Commands.LogQuoteContact;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.LogQuoteContact;

internal sealed class LogQuoteContactEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("quotes/{id:guid}/contact-log", async (Guid id, LogContactRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new LogQuoteContactCommand(id, r.Note, r.NextFollowUp, version), ct)).ToETagResult(http.Response, q => q.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(SalesTags.Quotes)
            .WithSummary("تسجيل تواصل مع عميل العرض (quotes.edit، If-Match): يحدّث آخر تواصل وموعد المتابعة ويحوّل new إلى contacted")
            .WithDescription("{ note?, nextFollowUp? }: الملاحظة حتى 300، والموعد من اليوم حتى +90 (وإلا اليوم + أيام المتابعة من الإعدادات). 200 + ETag + تفاصيل العرض. 400 Quote.FollowUpInvalid مع failedRules (nextFollowUp, note). عرض محوَّل أو خاسر: 409 Quote.Closed. يكتب نشاط quote.");
}
