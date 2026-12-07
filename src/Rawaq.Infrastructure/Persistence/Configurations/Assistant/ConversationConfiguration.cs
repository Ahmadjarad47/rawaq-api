using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Identity;

namespace Rawaq.Infrastructure.Persistence.Configurations.Assistant;

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("conversations", Schemas.Assistant, t =>
        {
            t.HasCheckConstraint("ck_conversations_title", $"char_length(title) <= {Conversation.TitleMaxLength}");
            t.HasCheckConstraint("ck_conversations_question_count", "question_count >= 0");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Title).HasMaxLength(Conversation.TitleMaxLength);

        // R2: a user's own chats, newest first (the list and its cursor).
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.UserId, c.LastMessageAt, c.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("ix_conversations_user_last");
    }
}
