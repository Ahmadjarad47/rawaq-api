using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.DailyTasks.Queries.GetDailyTasks;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Messaging.DailyTasks.GetDailyTasks;

internal sealed class GetDailyTasksEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("daily-tasks", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetDailyTasksQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.SetupView)
            .WithTags(MessagingTags.DailyTasks)
            .WithSummary("المهام اليومية وآخر تشغيلاتها (setup.view)")
            .WithDescription("{ hour, nextRunAt, tasks: [{ code, name{ar,en}, lastRuns: [{ day, status, attempt, startedAt, finishedAt, summary, error }] (آخر 7) }] }.");
}
