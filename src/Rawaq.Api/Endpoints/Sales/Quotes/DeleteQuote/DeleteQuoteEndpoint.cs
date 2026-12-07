using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Commands.DeleteQuote;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.DeleteQuote;

internal sealed class DeleteQuoteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("quotes/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteQuoteCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QuotesDelete)
            .WithTags(SalesTags.Quotes)
            .WithSummary("حذف عرض سعر (quotes.delete، If-Match): الجديد أو الخاسر فقط (سبام)، غيره 409 Quote.CannotDelete");
}
