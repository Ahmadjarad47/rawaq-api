using Mediator;
using Rawaq.Api.Endpoints.Sales.Quotes.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Commands.RemindQuote;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.RemindQuote;

internal sealed class RemindQuoteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("quotes/{id:guid}/remind", async (Guid id, RemindRequest? r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new RemindQuoteCommand(id, r?.Lang, version), ct)).ToETagResult(http.Response, m => m.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(SalesTags.Quotes)
            .WithSummary("تذكير عميل العرض بواتساب (quotes.edit، If-Match): يُضيف رسالة من القالب quote-reminder")
            .WithDescription("{ lang? }. 200 + ETag + { messageId, channel, status, waLink, remindersSent }. عرض محوَّل أو خاسر: 409 Quote.Closed، وصل حد التذكيرات: 409 Quote.ReminderLimit، القالب مطفي: 409 Message.TemplateInactive، رقم غير صالح: 422 Message.InvalidPhone، نص طويل: 422 Message.TooLong. موظف quotes.edit يقدر يعلّم الرسالة «تم الإرسال» (POST /messages/{id}/sent).");
}
