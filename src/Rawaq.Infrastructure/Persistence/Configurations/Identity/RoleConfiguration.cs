using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Identity;
using Rawaq.Infrastructure.Persistence.Auditing;

namespace Rawaq.Infrastructure.Persistence.Configurations.Identity;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles", Schemas.Identity, t =>
        {
            t.HasCheckConstraint("ck_roles_code", $"code ~ '{RoleCode.Pattern}'");
            t.HasCheckConstraint("ck_roles_name_length", "char_length(name) BETWEEN 1 AND 60");
            t.HasCheckConstraint("ck_roles_color", "color ~ '^#[0-9A-Fa-f]{6}$'");
        });

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Code).HasMaxLength(40);
        builder.Property(r => r.Name).HasMaxLength(Role.NameMaxLength);
        builder.Property(r => r.NameEn).HasMaxLength(Role.NameMaxLength);
        builder.Property(r => r.Description).HasMaxLength(Role.DescriptionMaxLength);
        builder.Property(r => r.Color).HasColumnType("character(7)");

        // lower(name) as a stored column: names are unique ignoring case (R6) and the query can use the index.
        builder.Property<string>("NameKey").HasColumnName("name_key").HasComputedColumnSql("lower(name)", stored: true).ExcludeFromAudit();

        builder.HasIndex(r => r.Code).IsUnique();
        builder.HasIndex("NameKey").IsUnique();
        // One system role only.
        builder.HasIndex(r => r.IsSystem).IsUnique().HasFilter("is_system");

        builder.HasMany(r => r.Permissions).WithOne().HasForeignKey(p => p.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Permissions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
