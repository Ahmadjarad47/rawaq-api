using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Boms.Queries.GetBoms;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Boms.GetBoms;

internal sealed class GetBomsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("boms", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetBomsQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.BomView)
            .WithTags(CatalogTags.Boms)
            .WithSummary("قوائم المواد (bom.view): صف لكل منتج عنده قائمة مع عدد البنود ودقائق المراحل وتكلفة المواد")
            .WithDescription("materialCost فاضي و costAvailable=false طالما المخزون (الجزء 07) مش موجود.");
}
