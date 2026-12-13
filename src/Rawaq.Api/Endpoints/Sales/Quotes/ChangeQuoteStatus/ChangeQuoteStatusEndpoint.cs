using Mediator;
using Rawaq.Api.Endpoints.Sales.Quotes.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Commands.ChangeQuoteStatus;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.ChangeQuoteStatus;

internal sealed class ChangeQuoteStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("quotes/{id:guid}/status", async (Guid id, ChangeQuoteStatusRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ChangeQuoteStatusCommand(id, r.Status, r.LostReason, r.LostNote, version), ct)).ToETagResult(http.Response, q => q.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(SalesTags.Quotes)
            .WithSummary("تغيير حالة عرض السعر (quotes.edit، If-Match): new→contacted، new→lost، contacted→lost، lost→contacted")
            .WithDescription("نفس الحالة: 200 بدون تغيير. غير مسموح: 409 Quote.InvalidTransition. converted: 422 Quote.UseConvert (بالتحويل فقط). lost لازم معه lostReason (كود lost-reason نشط) وlostNote اختيارية حتى 300: بدونه 400 Quote.LostReasonRequired، سبب مجهول أو مطفي 422 Quote.LostReasonUnknown، ويُمسح موعد المتابعة. إعادة الفتح (lost→contacted) تمسح السبب وتضع موعد متابعة جديد.");
}
