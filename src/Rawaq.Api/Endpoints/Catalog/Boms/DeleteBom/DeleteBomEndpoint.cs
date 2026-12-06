using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.Boms.Commands.DeleteBom;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.Boms.DeleteBom;

internal sealed class DeleteBomEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("boms/{productId:guid}", async (Guid productId, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteBomCommand(productId, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.BomDelete)
            .WithTags(CatalogTags.Boms)
            .WithSummary("حذف قائمة مواد (bom.delete، If-Match)");
}
