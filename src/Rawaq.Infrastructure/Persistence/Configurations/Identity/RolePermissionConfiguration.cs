using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Identity;

namespace Rawaq.Infrastructure.Persistence.Configurations.Identity;

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permissions", Schemas.Identity, t =>
            t.HasCheckConstraint("ck_role_permissions_perm", $"perm ~ '{Permissions.KeyPattern}'"));

        builder.HasKey(p => new { p.RoleId, p.Permission });
        builder.Property(p => p.Permission).HasColumnName("perm").HasMaxLength(40);
    }
}
