using Mediator;
using Rawaq.Api.Endpoints.Sales.Quotes.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Commands.UpdateQuoteFollowUp;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.UpdateQuoteFollowUp;

internal sealed class UpdateQuoteFollowUpEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("quotes/{id:guid}/follow-up", async (Guid id, UpdateFollowUpRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateQuoteFollowUpCommand(id, r.FollowUpAtSet, r.FollowUpAt, r.ValidUntilSet, r.ValidUntil, version), ct)).ToETagResult(http.Response, q => q.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(SalesTags.Quotes)
            .WithSummary("تعديل موعد المتابعة وصلاحية العرض المفتوح (quotes.edit، If-Match)")
            .WithDescription("{ followUpAt?, validUntil? }: الحقل الغايب ما بيتغيّر، followUpAt: null صريح = بدون متابعة. followUpAt من اليوم حتى +90، وvalidUntil من يوم الإنشاء حتى +180 (التمديد مسموح حتى لو منتهي). 400 Quote.FollowUpInvalid مع failedRules (followUpAt, validUntil). محوَّل أو خاسر: 409 Quote.Closed.");
}
