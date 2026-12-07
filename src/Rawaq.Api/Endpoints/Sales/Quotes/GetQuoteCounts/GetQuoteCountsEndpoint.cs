using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteCounts;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.GetQuoteCounts;

internal sealed class GetQuoteCountsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("quotes/counts", async (ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetQuoteCountsQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QuotesView)
            .WithTags(SalesTags.Quotes)
            .WithSummary("عدّادات التبويبات (quotes.view): all, new, contacted, converted, lost, openValue (مجموع new + contacted)");
}
