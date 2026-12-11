using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Messaging;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Messaging;

internal sealed class OutboundMessageConfiguration : IEntityTypeConfiguration<OutboundMessage>
{
    public void Configure(EntityTypeBuilder<OutboundMessage> builder)
    {
        var channels = string.Join(",", KebabCaseEnumConverter<MessageChannel>.AllTexts.Select(s => $"'{s}'"));
        var statuses = string.Join(",", KebabCaseEnumConverter<MessageStatus>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("outbound_messages", Schemas.Messaging, t =>
        {
            t.HasCheckConstraint("ck_outbound_messages_channel", $"channel IN ({channels})");
            t.HasCheckConstraint("ck_outbound_messages_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_outbound_messages_lang", "lang IN ('ar','en')");
            t.HasCheckConstraint("ck_outbound_messages_recipient", "(channel = 'email' AND to_email IS NOT NULL) OR (channel <> 'email' AND to_phone_digits IS NOT NULL)");
            t.HasCheckConstraint("ck_outbound_messages_sent", "(status = 'sent') = (sent_at IS NOT NULL)");
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.TemplateCode).HasMaxLength(41);
        builder.Property(m => m.ToName).HasMaxLength(150);
        builder.Property(m => m.ToPhone).HasMaxLength(CrmRules.PhoneMaxLength);
        builder.Property(m => m.ToPhoneDigits).HasMaxLength(15);
        builder.Property(m => m.ToEmail).HasMaxLength(CrmRules.EmailMaxLength);
        builder.Property(m => m.Lang).HasMaxLength(2);
        builder.Property(m => m.Channel).HasConversion<KebabCaseEnumConverter<MessageChannel>>().HasMaxLength(10);
        builder.Property(m => m.Status).HasConversion<KebabCaseEnumConverter<MessageStatus>>().HasMaxLength(10);
        builder.Property(m => m.Body).HasMaxLength(TemplateText.MaxLength);
        builder.Property(m => m.EmailSubject).HasMaxLength(MessageTemplate.SubjectMaxLength);
        builder.Property(m => m.SubjectType).HasMaxLength(40);
        builder.Property(m => m.DedupeKey).HasMaxLength(200);
        builder.Property(m => m.LastError).HasMaxLength(500);
        builder.Property(m => m.Attempts).HasDefaultValue((short)0);

        builder.HasOne<MessageTemplate>().WithMany().HasForeignKey(m => m.TemplateCode).HasPrincipalKey(t => t.Code).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(m => m.CustomerId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.QueuedBy).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.SentBy).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(m => m.DedupeKey).IsUnique().HasFilter("dedupe_key IS NOT NULL").HasDatabaseName("ux_outbound_messages_dedupe");
        builder.HasIndex(m => new { m.Status, m.QueuedAt }).HasDatabaseName("ix_outbound_messages_status");
        builder.HasIndex(m => new { m.SubjectType, m.SubjectId }).HasDatabaseName("ix_outbound_messages_subject");
        builder.HasIndex(m => new { m.CustomerId, m.QueuedAt }).IsDescending(false, true).HasDatabaseName("ix_outbound_messages_customer");
    }
}
