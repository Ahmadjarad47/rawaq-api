using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.MasterData;

namespace Rawaq.Infrastructure.Persistence.Configurations.MasterData;

internal sealed class SiteProjectConfiguration : IEntityTypeConfiguration<SiteProject>
{
    public void Configure(EntityTypeBuilder<SiteProject> builder)
    {
        builder.ToTable("site_projects", Schemas.MasterData, t =>
        {
            t.HasCheckConstraint("ck_site_projects_names", $"char_length(name_ar) BETWEEN 1 AND {SiteProject.NameMaxLength} AND char_length(name_en) BETWEEN 1 AND {SiteProject.NameMaxLength}");
            t.HasCheckConstraint("ck_site_projects_cities", $"char_length(city_ar) BETWEEN 1 AND {SiteProject.NameMaxLength} AND char_length(city_en) BETWEEN 1 AND {SiteProject.NameMaxLength}");
            t.HasCheckConstraint("ck_site_projects_doors", "doors > 0");
            t.HasCheckConstraint("ck_site_projects_year", "year BETWEEN 2000 AND 2100");
            t.HasCheckConstraint("ck_site_projects_sort_order", "sort_order >= 0");
            t.HasPinnedKindCheck("site_projects", "sector", LookupKinds.Sector);
            t.HasPinnedKindCheck("site_projects", "family", LookupKinds.DoorFamily);
            t.HasPinnedKindCheck("site_projects", "color", LookupKinds.DoorColor);
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Sector).HasMaxLength(LookupCode.MaxLength);
        builder.Property(p => p.Family).HasMaxLength(LookupCode.MaxLength);
        builder.Property(p => p.Color).HasMaxLength(LookupCode.MaxLength);
        builder.Property(p => p.NameAr).HasMaxLength(SiteProject.NameMaxLength);
        builder.Property(p => p.NameEn).HasMaxLength(SiteProject.NameMaxLength);
        builder.Property(p => p.CityAr).HasMaxLength(SiteProject.NameMaxLength);
        builder.Property(p => p.CityEn).HasMaxLength(SiteProject.NameMaxLength);
        builder.Property(p => p.Year).HasColumnType("smallint");

        builder.HasPinnedLookup(nameof(SiteProject.Sector), LookupKinds.Sector);
        builder.HasPinnedLookup(nameof(SiteProject.Family), LookupKinds.DoorFamily);
        builder.HasPinnedLookup(nameof(SiteProject.Color), LookupKinds.DoorColor);
    }
}
