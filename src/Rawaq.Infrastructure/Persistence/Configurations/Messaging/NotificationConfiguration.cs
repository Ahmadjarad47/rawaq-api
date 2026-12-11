using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Messaging;

namespace Rawaq.Infrastructure.Persistence.Configurations.Messaging;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        var severities = string.Join(",", NotificationSeverities.All.Select(s => $"'{s}'"));
        builder.ToTable("notifications", Schemas.Messaging, t =>
        {
            t.HasCheckConstraint("ck_notifications_kind", "kind ~ '^[a-z][a-z0-9-]{1,40}$'");
            t.HasCheckConstraint("ck_notifications_severity", $"severity IN ({severities})");
            t.HasCheckConstraint("ck_notifications_audience", "audience_permission IS NOT NULL OR audience_user_id IS NOT NULL");
            t.HasCheckConstraint("ck_notifications_permission", $"audience_permission IS NULL OR audience_permission ~ '{Permissions.KeyPattern}'");
            t.HasCheckConstraint("ck_notifications_link", "link IS NULL OR link LIKE '/admin/%'");
            t.HasCheckConstraint("ck_notifications_title", $"char_length(title_ar) BETWEEN 1 AND {Notification.TitleMaxLength} AND char_length(title_en) BETWEEN 1 AND {Notification.TitleMaxLength}");
            t.HasCheckConstraint("ck_notifications_body", $"char_length(body_ar) <= {Notification.BodyMaxLength} AND char_length(body_en) <= {Notification.BodyMaxLength}");
        });

        builder.HasKey(n => n.Id);
        builder.Property(n => n.Kind).HasMaxLength(Notification.KindMaxLength);
        builder.Property(n => n.Severity).HasMaxLength(4);
        builder.Property(n => n.TitleAr).HasMaxLength(Notification.TitleMaxLength);
        builder.Property(n => n.TitleEn).HasMaxLength(Notification.TitleMaxLength);
        builder.Property(n => n.BodyAr).HasMaxLength(Notification.BodyMaxLength);
        builder.Property(n => n.BodyEn).HasMaxLength(Notification.BodyMaxLength);
        builder.Property(n => n.Link).HasMaxLength(300);
        builder.Property(n => n.SubjectType).HasMaxLength(40);
        builder.Property(n => n.AudiencePermission).HasMaxLength(40);
        builder.Property(n => n.DedupeKey).HasMaxLength(200);

        builder.HasOne<User>().WithMany().HasForeignKey(n => n.AudienceUserId).OnDelete(DeleteBehavior.Cascade);

        // R1: one notification per dedupe key.
        builder.HasIndex(n => n.DedupeKey).IsUnique().HasFilter("dedupe_key IS NOT NULL").HasDatabaseName("ux_notifications_dedupe");
        builder.HasIndex(n => n.CreatedAt).IsDescending().HasDatabaseName("ix_notifications_created");
        builder.HasIndex(n => new { n.AudienceUserId, n.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_notifications_user_created");
        builder.HasIndex(n => n.ExpiresAt).HasDatabaseName("ix_notifications_expires");
    }
}
