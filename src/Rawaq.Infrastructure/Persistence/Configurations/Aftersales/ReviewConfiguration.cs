using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Auditing;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Aftersales;

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        var statuses = string.Join(",", KebabCaseEnumConverter<ReviewStatus>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("reviews", Schemas.Aftersales, t =>
        {
            t.HasCheckConstraint("ck_reviews_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_reviews_public_token", "public_token ~ '^[0-9a-f]{32}$'");
            t.HasCheckConstraint("ck_reviews_request_count", $"request_count BETWEEN 0 AND {Review.MaxRequests}");
            t.HasCheckConstraint("ck_reviews_rating", $"rating IS NULL OR rating BETWEEN {Review.MinRating} AND {Review.MaxRating}");
            t.HasCheckConstraint("ck_reviews_comment", $"comment IS NULL OR char_length(comment) <= {Review.MaxComment}");
            t.HasCheckConstraint("ck_reviews_display_name", $"display_name IS NULL OR char_length(display_name) <= {Review.MaxDisplayName}");
            t.HasCheckConstraint("ck_reviews_moderation_note", $"moderation_note IS NULL OR char_length(moderation_note) <= {Review.MaxNote}");
            t.HasCheckConstraint("ck_reviews_submitted", "(status IN ('submitted','approved','hidden')) = (rating IS NOT NULL AND submitted_at IS NOT NULL)");
            t.HasCheckConstraint("ck_reviews_approved_consent", "status <> 'approved' OR consent_publish");
        });

        builder.HasKey(r => r.Id);
        builder.Property(r => r.PublicToken).HasMaxLength(32).ExcludeFromAudit();
        builder.Property(r => r.Status).HasConversion<KebabCaseEnumConverter<ReviewStatus>>().HasMaxLength(10);
        builder.Property(r => r.InstalledOn).HasColumnType("date");
        builder.Property(r => r.RequestCount).HasColumnType("smallint").HasDefaultValue((short)0);
        builder.Property(r => r.ExpiresOn).HasColumnType("date");
        builder.Property(r => r.Rating).HasColumnType("smallint");
        builder.Property(r => r.Comment).HasMaxLength(Review.MaxComment);
        builder.Property(r => r.DisplayName).HasMaxLength(Review.MaxDisplayName);
        builder.Property(r => r.ConsentPublish).HasDefaultValue(false);
        builder.Property(r => r.City).HasMaxLength(80);
        builder.Property(r => r.Family).HasMaxLength(40);
        builder.Property(r => r.ModerationNote).HasMaxLength(Review.MaxNote);

        builder.HasOne<Order>().WithMany().HasForeignKey(r => r.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Team>().WithMany().HasForeignKey(r => r.TeamId).OnDelete(DeleteBehavior.Restrict);

        // One review per order; the secret link; the office list; the public site list (approved only); the team stats of part 24; the daily task (pending only).
        builder.HasIndex(r => r.OrderId).IsUnique().HasDatabaseName("ux_reviews_order");
        builder.HasIndex(r => r.PublicToken).IsUnique().HasDatabaseName("ux_reviews_public_token");
        builder.HasIndex(r => new { r.Status, r.SubmittedAt }).IsDescending(false, true).HasDatabaseName("ix_reviews_status_submitted");
        builder.HasIndex(r => r.SubmittedAt).IsDescending(true).HasFilter("status = 'approved'").HasDatabaseName("ix_reviews_approved");
        builder.HasIndex(r => new { r.TeamId, r.SubmittedAt }).HasDatabaseName("ix_reviews_team_submitted");
        builder.HasIndex(r => r.InstalledOn).HasFilter("status = 'pending'").HasDatabaseName("ix_reviews_pending");
    }
}
