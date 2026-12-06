using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Boms.Queries.GetBom;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Boms.GetBom;

internal sealed class GetBomEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("boms/{productId:guid}", async (Guid productId, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetBomQuery(productId), ct)).ToETagResult(response, b => b.Version))
            .RequireAuthorization(Permissions.BomView)
            .WithTags(CatalogTags.Boms)
            .WithSummary("قائمة مواد منتج (bom.view، ETag): البنود بالاسم والوحدة والتكلفة، الدقائق، تكلفة المواد. 404 إذا ما في قائمة");
}
