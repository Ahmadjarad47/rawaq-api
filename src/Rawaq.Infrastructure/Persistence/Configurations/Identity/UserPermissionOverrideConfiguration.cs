using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Identity;

namespace Rawaq.Infrastructure.Persistence.Configurations.Identity;

internal sealed class UserPermissionOverrideConfiguration : IEntityTypeConfiguration<UserPermissionOverride>
{
    public void Configure(EntityTypeBuilder<UserPermissionOverride> builder)
    {
        builder.ToTable("user_permission_overrides", Schemas.Identity, t =>
            t.HasCheckConstraint("ck_user_permission_overrides_perm", $"perm ~ '{Permissions.KeyPattern}'"));

        builder.HasKey(o => new { o.UserId, o.Permission });
        builder.Property(o => o.Permission).HasColumnName("perm").HasMaxLength(40);
        builder.Property(o => o.Allow).HasColumnName("allow");
    }
}
