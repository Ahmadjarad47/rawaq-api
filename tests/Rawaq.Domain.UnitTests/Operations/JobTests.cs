using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 08 R14 to R20: the job kind and stages, no Friday or Saturday, the status transitions, done is final, the edit and delete rules, and the stage the order gets (<c>stageForStatus</c>).</summary>
public sealed class JobTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Sunday = new(2026, 12, 6);
    private static readonly DateOnly Friday = new(2026, 12, 11);
    private static readonly DateOnly Saturday = new(2026, 12, 12);

    private static JobDraft Draft(DateOnly? date = null, TeamKind kind = TeamKind.Delivery, string? address = " فيلا القرين ") =>
        new(Guid.NewGuid(), Guid.NewGuid(), kind, date ?? Sunday, JobWindow.Am, address, "  ");

    private static Job NewJob(TeamKind kind = TeamKind.Delivery) => Job.Create(Draft(kind: kind)).Value;

    [Theory]
    [InlineData(TeamKind.Delivery, 3, 4)]
    [InlineData(TeamKind.Installation, 4, 5)]
    public void R14_R18_each_kind_has_a_schedule_stage_and_a_completion_stage(TeamKind kind, int schedule, int completion)
    {
        Assert.Equal(schedule, JobRules.ScheduleStage(kind));
        Assert.Equal(completion, JobRules.CompletionStage(kind));
    }

    [Theory]
    [InlineData(TeamKind.Delivery, JobStatus.Done, 3, 4)]
    [InlineData(TeamKind.Delivery, JobStatus.Done, 4, null)]
    [InlineData(TeamKind.Delivery, JobStatus.Done, 5, null)]
    [InlineData(TeamKind.Installation, JobStatus.Done, 4, 5)]
    [InlineData(TeamKind.Installation, JobStatus.Done, 5, null)]
    [InlineData(TeamKind.Delivery, JobStatus.Failed, 3, null)]
    [InlineData(TeamKind.Delivery, JobStatus.OnTheWay, 3, null)]
    [InlineData(TeamKind.Delivery, JobStatus.Planned, 3, null)]
    public void R18_only_done_moves_the_order_and_only_forward(TeamKind kind, JobStatus status, int current, int? expected) =>
        Assert.Equal(expected, JobRules.StageForStatus(kind, status, current));

    [Fact]
    public void R16_the_weekend_is_Friday_and_Saturday()
    {
        Assert.True(JobRules.IsWeekend(Friday));
        Assert.True(JobRules.IsWeekend(Saturday));
        Assert.False(JobRules.IsWeekend(Sunday));
        Assert.False(JobRules.IsWeekend(new DateOnly(2026, 12, 10)));
    }

    [Fact]
    public void R16_a_job_on_a_Friday_or_a_Saturday_is_refused()
    {
        Assert.Equal(JobErrors.Weekend, Job.Create(Draft(Friday)).Error);
        Assert.Equal(JobErrors.Weekend, Job.Create(Draft(Saturday)).Error);
    }

    [Fact]
    public void A_new_job_is_planned_with_trimmed_text_and_no_completion_time()
    {
        var job = Job.Create(Draft()).Value;

        Assert.Equal(JobStatus.Planned, job.Status);
        Assert.Equal("فيلا القرين", job.Address);
        Assert.Null(job.Notes);
        Assert.Null(job.CompletedAt);
    }

    [Fact]
    public void The_address_the_notes_and_the_window_are_checked()
    {
        Assert.Equal(JobErrors.AddressInvalid, Job.Create(Draft(address: " ")).Error);
        Assert.Equal(JobErrors.AddressInvalid, Job.Create(Draft(address: new string('a', 201))).Error);
        Assert.Equal(JobErrors.NotesInvalid, Job.Create(Draft() with { Notes = new string('n', 301) }).Error);
        Assert.Equal(JobErrors.WindowInvalid, Job.Create(Draft() with { Window = (JobWindow)9 }).Error);
        Assert.Equal(JobErrors.DateInvalid, Job.Create(Draft() with { Date = default }).Error);
    }

    [Theory]
    [InlineData(JobStatus.Planned, JobStatus.OnTheWay, true)]
    [InlineData(JobStatus.OnTheWay, JobStatus.Planned, true)]
    [InlineData(JobStatus.Planned, JobStatus.Done, true)]
    [InlineData(JobStatus.Planned, JobStatus.Failed, true)]
    [InlineData(JobStatus.OnTheWay, JobStatus.Done, true)]
    [InlineData(JobStatus.OnTheWay, JobStatus.Failed, true)]
    [InlineData(JobStatus.Failed, JobStatus.Planned, true)]
    [InlineData(JobStatus.Failed, JobStatus.OnTheWay, false)]
    [InlineData(JobStatus.Failed, JobStatus.Done, false)]
    [InlineData(JobStatus.Done, JobStatus.Planned, false)]
    [InlineData(JobStatus.Done, JobStatus.Failed, false)]
    [InlineData(JobStatus.Done, JobStatus.OnTheWay, false)]
    [InlineData(JobStatus.Planned, JobStatus.Planned, false)]
    [InlineData(JobStatus.Done, JobStatus.Done, false)]
    public void R17_the_allowed_status_transitions(JobStatus from, JobStatus to, bool allowed) => Assert.Equal(allowed, JobRules.CanTransition(from, to));

    [Fact]
    public void R17_done_stamps_the_completion_time_and_is_final()
    {
        var job = NewJob();

        Assert.True(job.ChangeStatus(JobStatus.Done, Now).IsSuccess);
        Assert.Equal(Now, job.CompletedAt);
        Assert.Equal(JobErrors.InvalidTransition, job.ChangeStatus(JobStatus.Planned, Now).Error);
        Assert.Equal(JobStatus.Done, job.Status);
    }

    [Fact]
    public void R17_a_failed_job_can_be_planned_again_and_has_no_completion_time()
    {
        var job = NewJob();
        job.ChangeStatus(JobStatus.Failed, Now);

        Assert.True(job.ChangeStatus(JobStatus.Planned, Now).IsSuccess);
        Assert.Equal(JobStatus.Planned, job.Status);
        Assert.Null(job.CompletedAt);
    }

    [Fact]
    public void R20_a_done_job_is_not_edited_and_an_edit_keeps_the_order_and_the_kind()
    {
        var job = NewJob(TeamKind.Installation);
        var team = Guid.NewGuid();
        var edit = new JobDraft(Guid.NewGuid(), team, TeamKind.Delivery, new DateOnly(2026, 12, 8), JobWindow.Pm, "عنوان جديد", "ملاحظة");

        Assert.True(job.Update(edit).IsSuccess);
        Assert.Equal(TeamKind.Installation, job.Kind);
        Assert.NotEqual(edit.OrderId, job.OrderId);
        Assert.Equal((team, new DateOnly(2026, 12, 8), JobWindow.Pm, "عنوان جديد", "ملاحظة"), (job.TeamId, job.JobDate, job.Window, job.Address, job.Notes));

        job.ChangeStatus(JobStatus.Done, Now);
        Assert.Equal(JobErrors.NotEditable, job.Update(edit).Error);
    }

    [Fact]
    public void R16_an_edit_to_a_Friday_is_refused()
    {
        var job = NewJob();

        Assert.Equal(JobErrors.Weekend, job.Update(Draft(Friday)).Error);
    }

    [Theory]
    [InlineData(JobStatus.Planned, true)]
    [InlineData(JobStatus.Failed, true)]
    [InlineData(JobStatus.OnTheWay, false)]
    [InlineData(JobStatus.Done, false)]
    public void R20_only_a_planned_or_failed_job_is_deleted(JobStatus status, bool deletable)
    {
        var job = NewJob();
        if (status == JobStatus.OnTheWay)
        {
            job.ChangeStatus(JobStatus.OnTheWay, Now);
        }
        else if (status != JobStatus.Planned)
        {
            job.ChangeStatus(status, Now);
        }

        Assert.Equal(deletable, job.CanDelete().IsSuccess);
    }

    [Theory]
    [InlineData("2026-12-09", "2026-12-06")]
    [InlineData("2026-12-06", "2026-12-06")]
    [InlineData("2026-12-12", "2026-12-06")]
    [InlineData("2026-12-13", "2026-12-13")]
    public void The_week_starts_on_Sunday(string day, string start) =>
        Assert.Equal(DateOnly.Parse(start, System.Globalization.CultureInfo.InvariantCulture), JobRules.WeekStart(DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture)));
}
