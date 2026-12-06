using Mediator;
using Rawaq.Api.Endpoints.MasterData.SiteProjects.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.SiteProjects.Commands.CreateSiteProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.MasterData.SiteProjects.CreateSiteProject;

internal sealed class CreateSiteProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("site-projects", async (SiteProjectRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateSiteProjectCommand(r.ToDraft()), ct))
                    .ToCreatedETagResult(response, x => x.Version, x => $"/api/v1/site-projects/{x.Id}"))
            .RequireAuthorization(Permissions.SetupCreate)
            .WithTags(MasterDataTags.SiteProjects)
            .WithSummary("إضافة مشروع موقع: القطاع والعائلة واللون أكواد موجودة وفعّالة");
}
