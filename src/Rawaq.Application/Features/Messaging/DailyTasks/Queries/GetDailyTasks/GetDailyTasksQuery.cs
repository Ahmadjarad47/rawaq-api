using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.DailyTasks.Common;

namespace Rawaq.Application.Features.Messaging.DailyTasks.Queries.GetDailyTasks;

/// <summary>The registered daily tasks with their last seven runs, the run hour and the next run (setup.view). Not cached.</summary>
public sealed record GetDailyTasksQuery : IQuery<DailyTasksResponse>;
