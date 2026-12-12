using Rawaq.Domain.Operations;

namespace Rawaq.Domain.UnitTests.Operations;

/// <summary>Spec 24 section 2.1 and R14: the first day of a job never changes, an edit to a different day counts one reschedule, a failure counts one fail.</summary>
public sealed class JobCountersTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateOnly Tuesday = new(2026, 12, 8);

    private static JobDraft Draft(DateOnly date, string? notes = null) => new(Guid.NewGuid(), Guid.NewGuid(), TeamKind.Delivery, date, JobWindow.Am, "فيلا القرين", notes);

    [Fact]
    public void A_new_job_remembers_its_first_day_and_starts_with_both_counters_at_zero()
    {
        var job = Job.Create(Draft(Monday)).Value;

        Assert.Equal(Monday, job.FirstJobDate);
        Assert.Equal(0, job.RescheduleCount);
        Assert.Equal(0, job.FailCount);
    }

    [Fact]
    public void S24_3_an_edit_on_the_same_day_does_not_count_a_reschedule()
    {
        var job = Job.Create(Draft(Monday)).Value;

        Assert.True(job.Update(Draft(Monday, "ملاحظة جديدة")).IsSuccess);

        Assert.Equal(0, job.RescheduleCount);
        Assert.Equal(Monday, job.FirstJobDate);
    }

    [Fact]
    public void An_edit_to_another_day_counts_one_reschedule_and_keeps_the_first_day()
    {
        var job = Job.Create(Draft(Monday)).Value;

        Assert.True(job.Update(Draft(Tuesday)).IsSuccess);
        Assert.True(job.Update(Draft(Monday)).IsSuccess);

        Assert.Equal(2, job.RescheduleCount);
        Assert.Equal(Monday, job.FirstJobDate);
        Assert.Equal(Monday, job.JobDate);
    }

    [Fact]
    public void A_refused_edit_changes_no_counter()
    {
        var job = Job.Create(Draft(Monday)).Value;

        Assert.True(job.Update(Draft(new DateOnly(2026, 12, 11))).IsFailure);

        Assert.Equal(0, job.RescheduleCount);
    }

    [Fact]
    public void S24_4_a_failed_job_planned_again_on_a_new_day_counts_a_fail_and_a_reschedule_and_can_still_be_done()
    {
        var job = Job.Create(Draft(Monday)).Value;

        Assert.True(job.ChangeStatus(JobStatus.Failed, Now).IsSuccess);
        Assert.True(job.Update(Draft(Tuesday)).IsSuccess);
        Assert.True(job.ChangeStatus(JobStatus.Planned, Now).IsSuccess);
        Assert.True(job.ChangeStatus(JobStatus.Done, Now).IsSuccess);

        Assert.Equal(1, job.FailCount);
        Assert.Equal(1, job.RescheduleCount);
        Assert.Equal(Monday, job.FirstJobDate);
    }

    [Fact]
    public void Every_failure_counts_and_the_other_changes_do_not()
    {
        var job = Job.Create(Draft(Monday)).Value;

        job.ChangeStatus(JobStatus.OnTheWay, Now);
        job.ChangeStatus(JobStatus.Planned, Now);
        job.ChangeStatus(JobStatus.Failed, Now);
        job.ChangeStatus(JobStatus.Planned, Now);
        job.ChangeStatus(JobStatus.Failed, Now);

        Assert.Equal(2, job.FailCount);
    }
}
