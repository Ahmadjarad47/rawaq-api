using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.DailyTasks.Common;

/// <summary>The setup screen of the daily tasks: the hour (Kuwait), the next scheduled moment and each task with its last runs.</summary>
public sealed record DailyTasksResponse(int Hour, DateTimeOffset NextRunAt, IReadOnlyList<DailyTaskItem> Tasks);
