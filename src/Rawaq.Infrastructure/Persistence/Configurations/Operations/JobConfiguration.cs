using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        var kinds = string.Join(",", KebabCaseEnumConverter<TeamKind>.AllTexts.Select(s => $"'{s}'"));
        var windows = string.Join(",", KebabCaseEnumConverter<JobWindow>.AllTexts.Select(s => $"'{s}'"));
        var statuses = string.Join(",", KebabCaseEnumConverter<JobStatus>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("jobs", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_jobs_kind", $"kind IN ({kinds})");
            t.HasCheckConstraint("ck_jobs_time_window", $"time_window IN ({windows})");
            t.HasCheckConstraint("ck_jobs_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_jobs_address", $"char_length(address) BETWEEN 1 AND {Job.AddressMaxLength}");
            t.HasCheckConstraint("ck_jobs_notes", $"notes IS NULL OR char_length(notes) <= {Job.NotesMaxLength}");
            t.HasCheckConstraint("ck_jobs_done", "status <> 'done' OR completed_at IS NOT NULL");
            t.HasCheckConstraint("ck_jobs_reschedule_count", "reschedule_count >= 0");
            t.HasCheckConstraint("ck_jobs_fail_count", "fail_count >= 0");
        });

        builder.HasKey(j => j.Id);
        builder.Property(j => j.Kind).HasConversion<KebabCaseEnumConverter<TeamKind>>().HasMaxLength(12);
        builder.Property(j => j.JobDate).HasColumnType("date");
        builder.Property(j => j.FirstJobDate).HasColumnType("date");
        builder.Property(j => j.RescheduleCount).HasDefaultValue((short)0);
        builder.Property(j => j.FailCount).HasDefaultValue((short)0);
        builder.Property(j => j.Window).HasColumnName("time_window").HasConversion<KebabCaseEnumConverter<JobWindow>>().HasMaxLength(2);
        builder.Property(j => j.Status).HasConversion<KebabCaseEnumConverter<JobStatus>>().HasMaxLength(10);
        builder.Property(j => j.Address).HasMaxLength(Job.AddressMaxLength);
        builder.Property(j => j.Notes).HasMaxLength(Job.NotesMaxLength);

        builder.HasOne<Order>().WithMany().HasForeignKey(j => j.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Team>().WithMany().HasForeignKey(j => j.TeamId).OnDelete(DeleteBehavior.Restrict);

        // The week view and the day and week counters.
        builder.HasIndex(j => j.JobDate, "ix_jobs_date").HasDatabaseName("ix_jobs_date");

        // The team x day grid and the RESTRICT check before a team is deleted (also the foreign key index).
        builder.HasIndex(j => new { j.TeamId, j.JobDate }).HasDatabaseName("ix_jobs_team_date");

        // The jobs of an order and the ready-to-schedule anti-join (also the foreign key index).
        builder.HasIndex(j => new { j.OrderId, j.Kind, j.Status }).HasDatabaseName("ix_jobs_order_kind_status");

        // R15: one live (not failed) job per order and kind; a failed one does not hold the slot. Two concurrent creates cannot both pass.
        builder.HasIndex(j => new { j.OrderId, j.Kind }).IsUnique().HasFilter("status <> 'failed'").HasDatabaseName("ux_jobs_live_per_order_kind");

        // The open jobs (planned or on the way): the open counter and the day list of the teams.
        builder.HasIndex(j => j.JobDate, "ix_jobs_open").HasFilter("status IN ('planned','on-the-way')").HasDatabaseName("ix_jobs_open");

        // Part 24: the done jobs of a team by completion time, and the planned jobs of a team by the first day they were put on (the team performance report).
        builder.HasIndex(j => new { j.TeamId, j.CompletedAt }).HasFilter("status = 'done'").HasDatabaseName("ix_jobs_team_completed");
        builder.HasIndex(j => new { j.TeamId, j.FirstJobDate }).HasDatabaseName("ix_jobs_team_first_date");
    }
}
