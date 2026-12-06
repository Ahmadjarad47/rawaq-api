using Mediator;
using Rawaq.Api.Endpoints.MasterData.Lookups.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Lookups.Commands.CreateLookup;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.MasterData.Lookups.CreateLookup;

internal sealed class CreateLookupEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("lookups", async (LookupRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateLookupCommand(r.ToDraft()), ct))
                    .ToCreatedETagResult(response, x => x.Version, x => $"/api/v1/lookups/{x.Id}"))
            .RequireAuthorization(Permissions.SetupCreate)
            .WithTags(MasterDataTags.Lookups)
            .WithSummary("إضافة عنصر. بدون code يتولّد من الاسم الإنجليزي ثم العربي (dark-oak، dark-oak-2...)");
}
