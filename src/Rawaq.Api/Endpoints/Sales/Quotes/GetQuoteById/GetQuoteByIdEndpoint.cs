using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Quotes.Queries.GetQuoteById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Quotes.GetQuoteById;

internal sealed class GetQuoteByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("quotes/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetQuoteByIdQuery(id), ct)).ToETagResult(response, q => q.Version))
            .RequireAuthorization(Permissions.QuotesView)
            .WithTags(SalesTags.Quotes)
            .WithSummary("عرض سعر واحد مع الأسطر والإكسسوارات (quotes.view، ETag). order: { id, no } أو null")
            .WithDescription("الأسطر لقطة غير قابلة للتعديل. order يكون null لحد ما يتحول العرض لطلب (الجزء 06).");
}
