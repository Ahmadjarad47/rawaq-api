using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Assistant;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Assistant;

internal sealed class ConversationMessageConfiguration : IEntityTypeConfiguration<ConversationMessage>
{
    public void Configure(EntityTypeBuilder<ConversationMessage> builder)
    {
        var roles = string.Join(",", KebabCaseEnumConverter<MessageRole>.AllTexts.Select(s => $"'{s}'"));
        var statuses = string.Join(",", KebabCaseEnumConverter<MessageStatus>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("messages", Schemas.Assistant, t =>
        {
            t.HasCheckConstraint("ck_messages_role", $"role IN ({roles})");
            t.HasCheckConstraint("ck_messages_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_messages_seq", "seq >= 1");
        });

        // Named: outbox.messages already owns pk_messages in the model.
        builder.HasKey(m => m.Id).HasName("pk_assistant_messages");
        builder.Property(m => m.Role).HasConversion<KebabCaseEnumConverter<MessageRole>>().HasMaxLength(12);
        builder.Property(m => m.Status).HasConversion<KebabCaseEnumConverter<MessageStatus>>().HasMaxLength(12);

        // text, not jsonb: the model turns are replayed exactly as stored (jsonb would reorder the keys of a tool input).
        builder.Property(m => m.Blocks).HasColumnType("text");
        builder.Property(m => m.Tools).HasColumnType("jsonb");
        builder.Property(m => m.StopReason).HasMaxLength(40);
        builder.Property(m => m.Model).HasMaxLength(80);
        builder.Property(m => m.ErrorCode).HasMaxLength(60);

        builder.HasOne<Conversation>().WithMany().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => new { m.ConversationId, m.Seq }).IsUnique().HasDatabaseName("ux_messages_conversation_seq");

        // R7 and the usage report: the questions of a period.
        builder.HasIndex(m => m.CreatedAt).HasDatabaseName("ix_messages_created_at");
    }
}
