using Mediator;
using Rawaq.Api.Endpoints.Operations.Teams.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Teams.Commands.UpdateTeam;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Teams.UpdateTeam;

internal sealed class UpdateTeamEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("teams/{id:guid}", async (Guid id, TeamRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateTeamCommand(id, r.Name, r.NameEn, r.Kind, r.MemberDrafts, r.Active, version, r.Capacity), ct)).ToETagResult(http.Response, t => t.Version))
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Teams)
            .WithSummary("تعديل فريق (delivery.edit، If-Match): تُستبدل الأعضاء كلهم مع ربطهم بالمستخدمين؛ capacity بلا قيمة تبقى كما هي")
            .WithDescription("فريق له مهام لا يغيّر نوعه (409 Team.KindLocked). 400 Team.NoMembers / CapacityInvalid / UserDuplicate، 422 Team.UserNotFound.");
}
