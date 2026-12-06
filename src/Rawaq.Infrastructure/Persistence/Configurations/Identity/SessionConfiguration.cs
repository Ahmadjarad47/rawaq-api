using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Identity;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Identity;

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        var reasons = string.Join(",", KebabCaseEnumConverter<SessionRevokeReason>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("sessions", Schemas.Identity, t =>
            t.HasCheckConstraint("ck_sessions_revoke_reason", $"revoke_reason IS NULL OR revoke_reason IN ({reasons})"));

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Device).HasMaxLength(100);
        builder.Property(s => s.Browser).HasMaxLength(100);
        builder.Property(s => s.UserAgent).HasMaxLength(400);
        builder.Property(s => s.Ip).HasColumnType("inet");
        builder.Property(s => s.Location).HasMaxLength(100);
        builder.Property(s => s.RevokeReason).HasConversion<KebabCaseEnumConverter<SessionRevokeReason>>().HasMaxLength(20);

        builder.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.UserId, s.LastSeenAt }).IsDescending(false, true).HasFilter("revoked_at IS NULL");
        builder.HasIndex(s => s.ExpiresAt);
    }
}
