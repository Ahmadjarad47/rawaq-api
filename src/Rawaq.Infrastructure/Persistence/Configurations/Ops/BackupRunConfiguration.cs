using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Ops;

namespace Rawaq.Infrastructure.Persistence.Configurations.Ops;

/// <summary><c>ops.backup_runs</c> (spec 26 section 2.4). The backup container writes it with <c>psql</c>; the API only reads it.</summary>
internal sealed class BackupRunConfiguration : IEntityTypeConfiguration<BackupRun>
{
    public void Configure(EntityTypeBuilder<BackupRun> builder)
    {
        builder.ToTable("backup_runs", Schemas.Ops, t =>
            t.HasCheckConstraint("ck_backup_runs_kind", "kind IN ('backup', 'offsite', 'restore_test')"));

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Kind).HasColumnType("text");
        builder.Property(r => r.File).HasColumnType("text");
        builder.Property(r => r.Sha256).HasColumnType("text");
        builder.Property(r => r.Message).HasColumnType("text");
        builder.Ignore(r => r.At);

        builder.HasIndex(r => new { r.Kind, r.StartedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_backup_runs_kind_started");
    }
}
