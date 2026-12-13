using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Messaging;

namespace Rawaq.Infrastructure.Persistence.Configurations.Messaging;

internal sealed class MessageTemplateConfiguration : IEntityTypeConfiguration<MessageTemplate>
{
    public void Configure(EntityTypeBuilder<MessageTemplate> builder)
    {
        builder.ToTable("message_templates", Schemas.Messaging, t =>
        {
            t.HasCheckConstraint("ck_message_templates_code", "code ~ '^[a-z][a-z0-9-]{1,40}$'");
            t.HasCheckConstraint("ck_message_templates_body", $"char_length(body_ar) BETWEEN 1 AND {TemplateText.MaxLength} AND char_length(body_en) BETWEEN 1 AND {TemplateText.MaxLength}");
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Code).HasMaxLength(41);
        builder.Property(m => m.NameAr).HasMaxLength(120);
        builder.Property(m => m.NameEn).HasMaxLength(120);
        builder.Property(m => m.BodyAr).HasMaxLength(TemplateText.MaxLength);
        builder.Property(m => m.BodyEn).HasMaxLength(TemplateText.MaxLength);
        builder.Property(m => m.EmailSubjectAr).HasMaxLength(MessageTemplate.SubjectMaxLength);
        builder.Property(m => m.EmailSubjectEn).HasMaxLength(MessageTemplate.SubjectMaxLength);
        builder.Property(m => m.WhatsappTemplateName).HasMaxLength(MessageTemplate.WhatsappNameMaxLength);
        builder.Property(m => m.Variables).HasColumnType("text[]");
        builder.Property(m => m.Active).HasDefaultValue(true);

        // The code is the business key (outbound messages point at it); the row id is the entity id like everywhere else.
        builder.HasAlternateKey(m => m.Code).HasName("ux_message_templates_code");
    }
}
