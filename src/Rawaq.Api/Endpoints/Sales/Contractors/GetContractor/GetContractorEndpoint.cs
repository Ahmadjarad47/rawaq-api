using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Contractors.Queries.GetContractor;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Contractors.GetContractor;

internal sealed class GetContractorEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers/{id:guid}/contractor", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetContractorQuery(id), ct);
                if (result.IsSuccess && result.Value.Terms is { } terms)
                {
                    response.SetETag(terms.Version);
                }

                return result.IsFailure ? result.Error.ToProblem() : Results.Ok(result.Value);
            })
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Contractors)
            .WithSummary("شروط المقاول وأسعاره الثابتة (orders.view، ETag نسخة الشروط)")
            .WithDescription("{ terms: {discountPercent, defaultRetentionPercent, paymentTermsDays, notes, version} أو null، prices: [{productId, productName, productNameEn, defaultWidth, defaultHeight, catalogPrice, unitPrice}] }. بدون شروط ما في ETag.");
}
