using Rawaq.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rawaq.Infrastructure.Persistence.Auditing;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("audit_log", Schemas.Public, t =>
            t.HasCheckConstraint("ck_audit_log_category", "category IN ('security','data')"));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Category).HasMaxLength(16);
        builder.Property(e => e.Action).HasMaxLength(100);
        builder.Property(e => e.ActorName).HasMaxLength(200);
        builder.Property(e => e.Entity).HasMaxLength(128);
        builder.Property(e => e.Target).HasMaxLength(200);
        builder.Property(e => e.Details).HasMaxLength(1000);
        builder.Property(e => e.Before).HasColumnType("jsonb");
        builder.Property(e => e.After).HasColumnType("jsonb");
        builder.Property(e => e.Ip).HasColumnType("inet");

        builder.HasIndex(e => new { e.At, e.Id }).IsDescending(true, true);
        builder.HasIndex(e => new { e.ActorId, e.At }).IsDescending(false, true);
        builder.HasIndex(e => new { e.Category, e.At }).IsDescending(false, true);
        builder.HasIndex(e => new { e.Action, e.At }).IsDescending(false, true);
        builder.HasIndex(e => new { e.Entity, e.EntityId, e.At }).IsDescending(false, false, true)
            .HasFilter("entity IS NOT NULL");
    }
}
