using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.DailyTasks.Commands.RunDailyTask;

internal sealed class RunDailyTaskCommandHandler(IDailyTaskRunner runner) : ICommandHandler<RunDailyTaskCommand, DailyTaskRunResult>
{
    public async ValueTask<Result<DailyTaskRunResult>> Handle(RunDailyTaskCommand command, CancellationToken cancellationToken) =>
        await runner.RunNowAsync(command.Code, cancellationToken);
}
