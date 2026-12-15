using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.MasterData;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Catalog;

/// <summary>
/// <c>catalog.product_media</c> (spec 28 section 2.1): the photos and the model of a product. The row goes with its product (CASCADE; the sweep removes the files, R16);
/// a photo's colour is a pinned <c>door-color</c> lookup (RESTRICT). Soft-deleted rows do not count towards the one live cover and the one live model.
/// </summary>
internal sealed class ProductMediaConfiguration : IEntityTypeConfiguration<ProductMedia>
{
    public void Configure(EntityTypeBuilder<ProductMedia> builder)
    {
        var kinds = string.Join(",", KebabCaseEnumConverter<MediaKind>.AllTexts.Select(s => $"'{s}'"));

        builder.ToTable("product_media", Schemas.Catalog, t =>
        {
            t.HasCheckConstraint("ck_product_media_kind", $"kind IN ({kinds})");
            t.HasCheckConstraint("ck_product_media_color", "kind = 'photo' OR color IS NULL");
            t.HasCheckConstraint("ck_product_media_cover", "kind = 'photo' OR NOT is_cover");
            t.HasCheckConstraint("ck_product_media_sort_order", $"sort_order BETWEEN 0 AND {ProductMediaLimits.MaxSortOrder}");
            t.HasCheckConstraint("ck_product_media_alt", $"(alt_ar IS NULL OR char_length(alt_ar) <= {ProductMediaLimits.AltMax}) AND (alt_en IS NULL OR char_length(alt_en) <= {ProductMediaLimits.AltMax})");
            t.HasCheckConstraint("ck_product_media_tint_material", $"tint_material IS NULL OR (kind = 'model' AND char_length(tint_material) BETWEEN 1 AND {ProductMediaLimits.TintMax})");
            t.HasCheckConstraint("ck_product_media_hash", "hash ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint("ck_product_media_original_name", $"char_length(original_name) BETWEEN 1 AND {ProductMediaLimits.OriginalNameMax}");
            t.HasCheckConstraint("ck_product_media_size", "size > 0");
            t.HasPinnedKindCheck("product_media", "color", LookupKinds.DoorColor);
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Kind).HasConversion<KebabCaseEnumConverter<MediaKind>>().HasMaxLength(10);
        builder.Property(m => m.Color).HasMaxLength(LookupCode.MaxLength);
        builder.Property(m => m.IsCover).HasDefaultValue(false);
        builder.Property(m => m.SortOrder).HasColumnType("smallint");
        builder.Property(m => m.AltAr).HasMaxLength(ProductMediaLimits.AltMax);
        builder.Property(m => m.AltEn).HasMaxLength(ProductMediaLimits.AltMax);
        builder.Property(m => m.TintMaterial).HasMaxLength(ProductMediaLimits.TintMax);
        builder.Property(m => m.Hash).HasMaxLength(64);
        builder.Property(m => m.OriginalName).HasMaxLength(ProductMediaLimits.OriginalNameMax);
        builder.Ignore(m => m.IsLive);
        builder.Ignore(m => m.Hash8);

        builder.HasOne<Product>().WithMany().HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Cascade);

        // The index (color_kind, color) created for this foreign key serves the colour usage counter and the RESTRICT check.
        builder.HasPinnedLookup(nameof(ProductMedia.Color), LookupKinds.DoorColor);

        // R7 and R4: one live cover and one live model per product; the product's list in order (live rows); the sweep of the soft-deleted ones (R16).
        builder.HasIndex(m => m.ProductId, "ux_product_media_cover").IsUnique().HasFilter("is_cover AND deleted_at IS NULL").HasDatabaseName("ux_product_media_cover");
        builder.HasIndex(m => m.ProductId, "ux_product_media_model").IsUnique().HasFilter("kind = 'model' AND deleted_at IS NULL").HasDatabaseName("ux_product_media_model");
        builder.HasIndex(m => new { m.ProductId, m.SortOrder }, "ix_product_media_product").HasFilter("deleted_at IS NULL").HasDatabaseName("ix_product_media_product");
        builder.HasIndex(m => m.DeletedAt).HasFilter("deleted_at IS NOT NULL").HasDatabaseName("ix_product_media_deleted");
    }
}
