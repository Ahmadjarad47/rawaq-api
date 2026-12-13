using Rawaq.Domain.Common;

namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>Runs one daily task now (the manual run of the setup screen, R17). The scheduled runs are the runner's own loop.</summary>
public interface IDailyTaskRunner
{
    /// <summary>Runs the task for today even when it is already done. <c>DailyTask.NotFound</c> for an unknown code, <c>DailyTask.Running</c> while it runs.</summary>
    Task<Result<DailyTaskRunResult>> RunNowAsync(string code, CancellationToken cancellationToken);

    /// <summary>The registered tasks (code and name).</summary>
    IReadOnlyList<IDailyTask> Tasks { get; }
}

/// <summary>The status (<c>done</c> or <c>failed</c>) and summary or error of a manual run.</summary>
public sealed record DailyTaskRunResult(string Status, string? Summary);
