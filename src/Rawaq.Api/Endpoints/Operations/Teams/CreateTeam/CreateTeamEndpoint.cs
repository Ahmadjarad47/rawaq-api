using Mediator;
using Rawaq.Api.Endpoints.Operations.Teams.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Teams.Commands.CreateTeam;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Teams.CreateTeam;

internal sealed class CreateTeamEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("teams", async (TeamRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateTeamCommand(r.Name, r.NameEn, r.Kind, r.MemberDrafts, r.Active, r.Capacity), ct))
                    .ToCreatedETagResult(response, t => t.Version, t => "/api/v1/teams/" + t.Id))
            .RequireAuthorization(Permissions.DeliveryCreate)
            .WithTags(OperationsTags.Teams)
            .WithSummary("فريق جديد (delivery.create): name وkind وcapacity (1..20، افتراضياً 4) وmembers (عضو واحد على الأقل، حتى 20: اسم أو {name, userId}) وactive (افتراضياً true)")
            .WithDescription("400 Team.NameInvalid / KindInvalid / NoMembers / MemberInvalid / CapacityInvalid / UserDuplicate، 422 Team.UserNotFound. العضو المربوط بلا اسم ياخد اسم المستخدم. 201 مع ETag؛ الرد فيه capacity وmemberDetails:[{position,name,userId,userName,userNameEn}].");
}
