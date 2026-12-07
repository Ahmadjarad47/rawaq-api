using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Activities.Queries.GetActivities;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Activities.GetActivities;

internal sealed class GetActivitiesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("activities", async (int? limit, string? after, string? since, string? kind, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetActivitiesQuery(limit, after, since, kind), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DashboardView)
            .WithTags(CrmTags.Activities)
            .WithSummary("سجل النشاط بالمؤشر، الأحدث أولاً (dashboard.view): limit حتى 100، after، since، kind")
            .WithDescription("الرد { items, nextCursor, hasMore }. مع since: nextCursor دائماً null. يكتبه الخادم فقط.");
}
