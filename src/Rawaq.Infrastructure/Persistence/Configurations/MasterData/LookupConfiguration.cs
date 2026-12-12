using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.MasterData;

namespace Rawaq.Infrastructure.Persistence.Configurations.MasterData;

internal sealed class LookupConfiguration : IEntityTypeConfiguration<Lookup>
{
    public void Configure(EntityTypeBuilder<Lookup> builder)
    {
        var kinds = string.Join(",", LookupKinds.All.Select(k => $"'{k}'"));
        var materials = string.Join(",", Lookup.Materials.Select(k => $"'{k}'"));
        var shapes = string.Join(",", Lookup.Shapes.Select(k => $"'{k}'"));
        var accKinds = string.Join(",", Lookup.AccessoryKinds.Select(k => $"'{k}'"));

        builder.ToTable("lookups", Schemas.MasterData, t =>
        {
            t.HasCheckConstraint("ck_lookups_kind", $"kind IN ({kinds})");
            t.HasCheckConstraint("ck_lookups_code", $"code ~ '{LookupCode.Pattern}' AND char_length(code) <= {LookupCode.MaxLength}");
            t.HasCheckConstraint("ck_lookups_name_ar", $"char_length(name_ar) BETWEEN 1 AND {Lookup.NameMaxLength}");
            t.HasCheckConstraint("ck_lookups_name_en", $"char_length(name_en) <= {Lookup.NameMaxLength}");
            t.HasCheckConstraint("ck_lookups_sort_order", "sort_order >= 0");
            t.HasCheckConstraint("ck_lookups_material", $"material IS NULL OR material IN ({materials})");
            t.HasCheckConstraint("ck_lookups_shape", $"shape IS NULL OR shape IN ({shapes})");
            t.HasCheckConstraint("ck_lookups_hex", "hex IS NULL OR hex ~ '^#[0-9A-Fa-f]{6}$'");
            t.HasCheckConstraint("ck_lookups_price", "price IS NULL OR price >= 0");
            t.HasCheckConstraint("ck_lookups_acc_kind", $"acc_kind IS NULL OR acc_kind IN ({accKinds})");
            t.HasCheckConstraint("ck_lookups_category_kind", $"category_kind = '{LookupKinds.DefectCategory}'");
            t.HasCheckConstraint("ck_lookups_door_type_material", $"kind <> '{LookupKinds.DoorType}' OR material IS NOT NULL");
            t.HasCheckConstraint("ck_lookups_door_family_shape", $"kind <> '{LookupKinds.DoorFamily}' OR shape IS NOT NULL");
            t.HasCheckConstraint("ck_lookups_door_color_hex", $"kind <> '{LookupKinds.DoorColor}' OR hex IS NOT NULL");
            t.HasCheckConstraint("ck_lookups_accessory_fields", $"kind <> '{LookupKinds.Accessory}' OR (price IS NOT NULL AND acc_kind IS NOT NULL)");
            t.HasCheckConstraint("ck_lookups_check_item_category", $"kind <> '{LookupKinds.CheckItem}' OR category IS NOT NULL");
            t.HasCheckConstraint("ck_lookups_warranty_months", $"warranty_months IS NULL OR (kind = '{LookupKinds.DoorFamily}' AND warranty_months BETWEEN 0 AND {Lookup.MaxWarrantyMonths})");
        });

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Kind).HasMaxLength(20);
        builder.Property(l => l.Code).HasMaxLength(LookupCode.MaxLength);
        builder.Property(l => l.NameAr).HasMaxLength(Lookup.NameMaxLength);
        builder.Property(l => l.NameEn).HasMaxLength(Lookup.NameMaxLength);
        builder.Property(l => l.Material).HasMaxLength(8);
        builder.Property(l => l.Shape).HasMaxLength(16);
        builder.Property(l => l.Hex).HasColumnType("character(7)");
        builder.Property(l => l.Price).HasPrecision(12, 3);
        builder.Property(l => l.AccKind).HasMaxLength(16);
        builder.Property(l => l.Category).HasMaxLength(LookupCode.MaxLength);
        builder.Property(l => l.Icon).HasMaxLength(Lookup.IconMaxLength);
        builder.Property(l => l.DescAr).HasMaxLength(Lookup.DescriptionMaxLength);
        builder.Property(l => l.DescEn).HasMaxLength(Lookup.DescriptionMaxLength);
        builder.Property(l => l.DoorTypes).HasColumnType("text[]");
        builder.Property(l => l.WarrantyMonths).HasColumnType("smallint");

        // (kind, code) is unique (R2) and is the target of every composite foreign key that points at a lookup.
        builder.HasAlternateKey(l => new { l.Kind, l.Code });

        // A check item points at its defect category: the pinned kind lives in category_kind, the foreign key is partial (NULL for other kinds).
        builder.Property<string>("CategoryKind").IsRequired().HasMaxLength(20).HasDefaultValue(LookupKinds.DefectCategory);
        builder.HasOne<Lookup>()
            .WithMany()
            .HasForeignKey("CategoryKind", nameof(Lookup.Category))
            .HasPrincipalKey(nameof(Lookup.Kind), nameof(Lookup.Code))
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex("CategoryKind", nameof(Lookup.Category)).HasFilter($"kind = '{LookupKinds.CheckItem}'");
    }
}
