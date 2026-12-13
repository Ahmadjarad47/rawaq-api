using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.DailyTasks.Common;

/// <summary>A task and its last seven runs (newest first).</summary>
public sealed record DailyTaskItem(string Code, LocalizedText Name, IReadOnlyList<DailyTaskRunItem> LastRuns);
