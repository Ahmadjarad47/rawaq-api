namespace Rawaq.Domain.Messaging;

/// <summary>
/// One run of a daily task on one day (<c>messaging.daily_job_runs</c>, key: task and day). The key is what makes a task run once a day however many instances race (R15).
/// </summary>
public sealed class DailyJobRun
{
    public const string Running = "running";
    public const string Done = "done";
    public const string Failed = "failed";
    public const int MaxAttempts = 3;
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(30);

    private DailyJobRun()
    {
    }

    public string TaskCode { get; private set; } = string.Empty;

    public DateOnly Day { get; private set; }

    public string Status { get; private set; } = Running;

    public short Attempt { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    public string? Summary { get; private set; }

    public string? Error { get; private set; }
}
