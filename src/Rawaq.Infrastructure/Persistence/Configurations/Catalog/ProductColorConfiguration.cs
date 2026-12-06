using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.MasterData;

namespace Rawaq.Infrastructure.Persistence.Configurations.Catalog;

internal sealed class ProductColorConfiguration : IEntityTypeConfiguration<ProductColor>
{
    public void Configure(EntityTypeBuilder<ProductColor> builder)
    {
        builder.ToTable("product_colors", Schemas.Catalog, t =>
        {
            t.HasCheckConstraint("ck_product_colors_sort_order", "sort_order >= 0");
            t.HasPinnedKindCheck("product_colors", "color", LookupKinds.DoorColor);
        });

        builder.HasKey(c => new { c.ProductId, c.Color });
        builder.Property(c => c.Color).HasMaxLength(LookupCode.MaxLength);
        builder.Property(c => c.SortOrder).HasColumnType("smallint");

        // The index (color_kind, color) created for this foreign key serves the colour usage counter and the RESTRICT check.
        builder.HasPinnedLookup(nameof(ProductColor.Color), LookupKinds.DoorColor);
    }
}
