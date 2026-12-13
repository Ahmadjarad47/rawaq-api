using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Teams.Queries.GetTeams;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Teams.GetTeams;

internal sealed class GetTeamsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("teams", async (string? kind, bool? active, ISender sender, CancellationToken ct) => (await sender.Send(new GetTeamsQuery(kind, active), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Teams)
            .WithSummary("فرق التوصيل والتركيب (delivery.view): kind: delivery|installation، active")
            .WithDescription("كل صف: id, name, nameEn, kind, members (مصفوفة أسماء), active, version، ومن الجزء 16 capacity وmemberDetails:[{position,name,userId,userName,userNameEn}]. مخزّنة 5 دقائق.");
}
