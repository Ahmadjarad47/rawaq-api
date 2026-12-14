using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Teams.Queries.GetLinkableUsers;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Teams.GetLinkableUsers;

internal sealed class GetLinkableUsersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("teams/linkable-users", async (string? q, ISender sender, CancellationToken ct) => (await sender.Send(new GetLinkableUsersQuery(q), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Teams)
            .WithSummary("المستخدمون القابلون للربط بعضو فريق (delivery.edit): q للبحث بالاسم أو الإيميل، حتى 50")
            .WithDescription("غير المحذوفين وغير الموقوفين: [{ id, name, nameEn, email, roleName, roleNameEn, teams:[{id,name,nameEn}] }] بترتيب الاسم. لا يحتاج users.view.");
}
