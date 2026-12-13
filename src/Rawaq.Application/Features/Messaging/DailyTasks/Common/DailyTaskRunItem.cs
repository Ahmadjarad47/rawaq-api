namespace Rawaq.Application.Features.Messaging.DailyTasks.Common;

/// <summary>One run of a task on a day.</summary>
public sealed record DailyTaskRunItem(DateOnly Day, string Status, int Attempt, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string? Summary, string? Error);
