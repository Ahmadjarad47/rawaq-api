using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.DailyTasks.Commands.RunDailyTask;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Messaging.DailyTasks.RunDailyTask;

internal sealed class RunDailyTaskEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("daily-tasks/{code}/run", async (string code, ISender sender, CancellationToken ct) => (await sender.Send(new RunDailyTaskCommand(code), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MessagingTags.DailyTasks)
            .WithSummary("شغّل مهمة يومية هلق (setup.edit)")
            .WithDescription("200 { status, summary } (done أو failed). بتنشغل حتى لو انتهت اليوم (المهام idempotent). 409 DailyTask.Running، 404 DailyTask.NotFound.");
}
