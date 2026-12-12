using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>
/// A delivery or installation job (<c>operations.jobs</c>, spec 08): one team takes one order to the site, or fits it, on a day and half-day. A live (not failed) job per order and kind is enforced by a
/// unique index (R15). A job is planned, then on the way, then done or failed; done is final (R17). The stage effect of finishing is the handler work (through the order stage service).
/// </summary>
public sealed class Job : AuditableEntity
{
    public const int AddressMaxLength = 200;
    public const int NotesMaxLength = 300;

    private Job()
    {
    }

    public Guid OrderId { get; private set; }

    public TeamKind Kind { get; private set; }

    public Guid TeamId { get; private set; }

    public DateOnly JobDate { get; private set; }

    public JobWindow Window { get; private set; }

    public JobStatus Status { get; private set; }

    public string Address { get; private set; } = string.Empty;

    public string? Notes { get; private set; }

    /// <summary>Set when the job is done.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Part 24: the first day the job was put on; fixed at creation and never changed, so "on time" is measured against it and a later move cannot hide a delay.</summary>
    public DateOnly FirstJobDate { get; private set; }

    /// <summary>Part 24: how many times an edit moved the job to a different day.</summary>
    public short RescheduleCount { get; private set; }

    /// <summary>Part 24: how many times the job was turned to failed.</summary>
    public short FailCount { get; private set; }

    /// <summary>R16 and the limits of the text fields.</summary>
    public static Result Validate(JobDraft d)
    {
        if (d.Date == default)
        {
            return JobErrors.DateInvalid;
        }

        if (!Enum.IsDefined(d.Window))
        {
            return JobErrors.WindowInvalid;
        }

        if (d.Address?.Trim().Length is not (> 0 and <= AddressMaxLength))
        {
            return JobErrors.AddressInvalid;
        }

        if ((d.Notes?.Trim().Length ?? 0) > NotesMaxLength)
        {
            return JobErrors.NotesInvalid;
        }

        return JobRules.IsWeekend(d.Date) ? JobErrors.Weekend : Result.Success();
    }

    /// <summary>R14 to R16: a new planned job. The team kind, the order stage and the uniqueness are the handler checks.</summary>
    public static Result<Job> Create(JobDraft draft)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var job = new Job { OrderId = draft.OrderId, Kind = draft.Kind, Status = JobStatus.Planned };
        job.Assign(draft);
        job.FirstJobDate = draft.Date;
        return job;
    }

    /// <summary>R20: changes the team, the day, the window, the address and the notes of a job that is not done. The order and the kind stay.</summary>
    public Result Update(JobDraft draft)
    {
        if (Status == JobStatus.Done)
        {
            return JobErrors.NotEditable;
        }

        if (Validate(draft with { OrderId = OrderId, Kind = Kind }) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        if (draft.Date != JobDate)
        {
            RescheduleCount++;
        }

        Assign(draft);
        return Result.Success();
    }

    /// <summary>R17 and R18: moves to a new status; <c>done</c> stamps the completion time.</summary>
    public Result ChangeStatus(JobStatus status, DateTimeOffset now)
    {
        if (!Enum.IsDefined(status))
        {
            return JobErrors.StatusInvalid;
        }

        if (!JobRules.CanTransition(Status, status))
        {
            return JobErrors.InvalidTransition;
        }

        Status = status;
        if (status == JobStatus.Failed)
        {
            FailCount++;
        }

        CompletedAt = status == JobStatus.Done ? now : null;
        return Result.Success();
    }

    /// <summary>R20: only a planned or a failed job is deleted.</summary>
    public Result CanDelete() => Status is JobStatus.Planned or JobStatus.Failed ? Result.Success() : JobErrors.NotDeletable;

    private void Assign(JobDraft d)
    {
        TeamId = d.TeamId;
        JobDate = d.Date;
        Window = d.Window;
        Address = d.Address!.Trim();
        Notes = string.IsNullOrWhiteSpace(d.Notes) ? null : d.Notes.Trim();
    }
}
