using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Activities.Queries.GetActivityById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Activities.GetActivityById;

internal sealed class GetActivityByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("activities/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetActivityByIdQuery(id), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DashboardView)
            .WithTags(CrmTags.Activities)
            .WithSummary("سطر نشاط واحد (dashboard.view) لما يوصل حدث activities");
}
