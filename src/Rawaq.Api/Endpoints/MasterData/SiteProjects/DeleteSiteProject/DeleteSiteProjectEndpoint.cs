using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.SiteProjects.Commands.DeleteSiteProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.MasterData.SiteProjects.DeleteSiteProject;

internal sealed class DeleteSiteProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("site-projects/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteSiteProjectCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.SetupDelete)
            .WithTags(MasterDataTags.SiteProjects)
            .WithSummary("حذف مشروع موقع (If-Match)");
}
