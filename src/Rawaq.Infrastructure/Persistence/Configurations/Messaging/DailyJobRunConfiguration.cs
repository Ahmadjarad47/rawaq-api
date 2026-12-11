using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Messaging;

namespace Rawaq.Infrastructure.Persistence.Configurations.Messaging;

internal sealed class DailyJobRunConfiguration : IEntityTypeConfiguration<DailyJobRun>
{
    public void Configure(EntityTypeBuilder<DailyJobRun> builder)
    {
        builder.ToTable("daily_job_runs", Schemas.Messaging, t =>
            t.HasCheckConstraint("ck_daily_job_runs_status", "status IN ('running','done','failed')"));

        // R15: the key is what makes a task run once a day, however many instances race for it.
        builder.HasKey(r => new { r.TaskCode, r.Day });
        builder.Property(r => r.TaskCode).HasMaxLength(41);
        builder.Property(r => r.Day).HasColumnType("date");
        builder.Property(r => r.Status).HasMaxLength(7);
        builder.Property(r => r.Summary).HasMaxLength(500);
        builder.Property(r => r.Error).HasMaxLength(500);
    }
}
