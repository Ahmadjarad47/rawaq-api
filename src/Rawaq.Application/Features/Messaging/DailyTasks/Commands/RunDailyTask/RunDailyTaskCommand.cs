using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.DailyTasks.Commands.RunDailyTask;

/// <summary>R17: runs a daily task now for today, even when it is already done (tasks are idempotent). <c>DailyTask.Running</c> while it runs, <c>DailyTask.NotFound</c> for an unknown code. The runner owns the transaction.</summary>
public sealed record RunDailyTaskCommand(string Code) : ICommand<DailyTaskRunResult>;
