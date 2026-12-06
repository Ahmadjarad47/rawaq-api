using Mediator;
using Rawaq.Api.Endpoints.MasterData.SiteProjects.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.SiteProjects.Commands.UpdateSiteProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.MasterData.SiteProjects.UpdateSiteProject;

internal sealed class UpdateSiteProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("site-projects/{id:guid}", async (Guid id, SiteProjectRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateSiteProjectCommand(id, r.ToDraft(), version), ct)).ToETagResult(http.Response, x => x.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.SiteProjects)
            .WithSummary("تعديل مشروع موقع (If-Match). التعطيل بيخفيه من الحزمة العامة");
}
