using Mediator;
using Rawaq.Api.Endpoints.MasterData.Lookups.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Lookups.Commands.UpdateLookup;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.MasterData.Lookups.UpdateLookup;

internal sealed class UpdateLookupEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("lookups/{id:guid}", async (Guid id, LookupRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateLookupCommand(id, r.ToDraft(), version), ct)).ToETagResult(http.Response, x => x.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Lookups)
            .WithSummary("تعديل عنصر (If-Match). kind و code ما بيتغيّروا؛ تعطيل آخر عنصر فعّال من نوع باب/عائلة/لون ممنوع");
}
