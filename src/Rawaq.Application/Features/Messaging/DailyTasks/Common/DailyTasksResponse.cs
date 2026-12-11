using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.DailyTasks.Common;

/// <summary>The setup screen of the daily tasks: the hour (Kuwait), the next scheduled moment and each task with its last runs.</summary>
public sealed record DailyTasksResponse(int Hour, DateTimeOffset NextRunAt, IReadOnlyList<DailyTaskItem> Tasks);

/// <summary>A task and its last seven runs (newest first).</summary>
public sealed record DailyTaskItem(string Code, LocalizedText Name, IReadOnlyList<DailyTaskRunItem> LastRuns);

/// <summary>One run of a task on a day.</summary>
public sealed record DailyTaskRunItem(DateOnly Day, string Status, int Attempt, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string? Summary, string? Error);
