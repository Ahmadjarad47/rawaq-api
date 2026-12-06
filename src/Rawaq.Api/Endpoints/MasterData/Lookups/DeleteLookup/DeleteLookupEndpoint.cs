using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Lookups.Commands.DeleteLookup;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.MasterData.Lookups.DeleteLookup;

internal sealed class DeleteLookupEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("lookups/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteLookupCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.SetupDelete)
            .WithTags(MasterDataTags.Lookups)
            .WithSummary("حذف عنصر (If-Match). المستعمل: 409 Lookup.InUse مع usage، والبديل التعطيل");
}
