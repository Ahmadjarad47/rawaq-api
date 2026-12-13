namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>
/// A task that runs once a day (R15). It runs in its own scope and transaction (the runner saves and commits), so it only adds entities and never calls <c>SaveChanges</c>;
/// it must be idempotent (dedupe keys), because a manual run or a retry repeats it.
/// </summary>
public interface IDailyTask
{
    /// <summary>The stable code (a lower-case slug).</summary>
    string Code { get; }

    /// <summary>The name shown in the setup screen.</summary>
    LocalizedText Name { get; }

    /// <summary>Does the work for the business day <paramref name="day"/> (Kuwait).</summary>
    Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct);
}
