using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Catalog.CostProfiles.Commands.DeleteCostProfile;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Catalog.CostProfiles.DeleteCostProfile;

internal sealed class DeleteCostProfileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("cost-profiles/{productId:guid}", async (Guid productId, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteCostProfileCommand(productId, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AccountingDelete)
            .WithTags(CatalogTags.CostProfiles)
            .WithSummary("حذف ملف تكلفة (accounting.delete، If-Match)");
}
