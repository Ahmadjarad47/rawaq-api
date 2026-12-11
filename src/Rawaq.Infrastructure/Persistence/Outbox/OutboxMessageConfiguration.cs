using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rawaq.Infrastructure.Persistence.Outbox;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("messages", Schemas.Outbox, t =>
            t.HasCheckConstraint("ck_messages_type", "type IN ('change','activity','session-revoked','notification')"));
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(32);
        builder.Property(m => m.Payload).HasColumnType("jsonb");
        builder.Property(m => m.Attempts).HasDefaultValue(0);

        // The processor picks the next batch without scanning the table.
        builder.HasIndex(m => new { m.OccurredAt, m.Id }).HasFilter("processed_at IS NULL").HasDatabaseName("ix_messages_pending");

        // Nightly cleanup of processed rows older than 7 days.
        builder.HasIndex(m => m.OccurredAt).HasMethod("brin").HasDatabaseName("ix_messages_occurred_at_brin");
    }
}
