using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.CostProfiles.Queries.GetCostProfile;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.CostProfiles.GetCostProfile;

internal sealed class GetCostProfileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("cost-profiles/{productId:guid}", async (Guid productId, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetCostProfileQuery(productId), ct)).ToETagResult(response, c => c.Version))
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(CatalogTags.CostProfiles)
            .WithSummary("ملف تكلفة منتج (accounting.view، ETag). 404 إذا ما في ملف (الشاشة بتعرض أصفار)");
}
