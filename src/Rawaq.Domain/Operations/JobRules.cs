namespace Rawaq.Domain.Operations;

/// <summary>The pure rules of the jobs (the front end <c>delivery.ts</c>).</summary>
public static class JobRules
{
    /// <summary>R14: the stage an order is at when a job of this kind is scheduled: ready (3) for a delivery, delivered (4) for an installation.</summary>
    public static int ScheduleStage(TeamKind kind) => kind == TeamKind.Delivery ? 3 : 4;

    /// <summary>R18: the stage an order reaches when a job of this kind is done: delivered (4) or installed (5).</summary>
    public static int CompletionStage(TeamKind kind) => kind == TeamKind.Delivery ? 4 : 5;

    /// <summary>R16: Friday and Saturday are the Kuwait weekend; no job is planned on them (fixed, apart from the factory working days).</summary>
    public static bool IsWeekend(DateOnly date) => date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;

    /// <summary>R18: the stage to apply after a status change; null when the order must not move (done only, and only forward).</summary>
    public static int? StageForStatus(TeamKind kind, JobStatus status, int currentStage) =>
        status == JobStatus.Done && currentStage < CompletionStage(kind) ? CompletionStage(kind) : null;

    /// <summary>R17: planned and on-the-way swap, either finishes as done or failed, a failed job is planned again, done is final.</summary>
    public static bool CanTransition(JobStatus from, JobStatus to) => (from, to) switch
    {
        (JobStatus.Planned, JobStatus.OnTheWay) => true,
        (JobStatus.OnTheWay, JobStatus.Planned) => true,
        (JobStatus.Planned or JobStatus.OnTheWay, JobStatus.Done or JobStatus.Failed) => true,
        (JobStatus.Failed, JobStatus.Planned) => true,
        _ => false,
    };

    /// <summary>The job is planned or on the way (the front end <c>isOpenJob</c>).</summary>
    public static bool IsOpen(JobStatus status) => status is JobStatus.Planned or JobStatus.OnTheWay;

    /// <summary>The Sunday that starts the week of <paramref name="day"/> (the week runs Sunday to Saturday).</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(int)day.DayOfWeek);
}
