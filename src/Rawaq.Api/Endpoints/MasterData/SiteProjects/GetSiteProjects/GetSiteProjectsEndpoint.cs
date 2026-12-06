using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.SiteProjects.Queries.GetSiteProjects;

namespace Rawaq.Api.Endpoints.MasterData.SiteProjects.GetSiteProjects;

internal sealed class GetSiteProjectsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("site-projects", async (bool? active, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetSiteProjectsQuery(active), ct)).ToHttpResult())
            .WithTags(MasterDataTags.SiteProjects)
            .WithSummary("مشاريع الموقع (أي مستخدم مسجّل)، active اختياري");
}
