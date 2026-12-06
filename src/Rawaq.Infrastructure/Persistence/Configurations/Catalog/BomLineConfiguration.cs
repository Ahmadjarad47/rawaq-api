using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;

namespace Rawaq.Infrastructure.Persistence.Configurations.Catalog;

internal sealed class BomLineConfiguration : IEntityTypeConfiguration<BomLine>
{
    public void Configure(EntityTypeBuilder<BomLine> builder)
    {
        builder.ToTable("bom_lines", Schemas.Catalog, t =>
        {
            t.HasCheckConstraint("ck_bom_lines_qty", "qty_per_door > 0");
            t.HasCheckConstraint("ck_bom_lines_waste", "waste_pct BETWEEN 0 AND 100");
        });

        builder.HasKey(l => new { l.ProductId, l.LineNo });
        builder.Ignore(l => l.QtyWithWaste);
        builder.Property(l => l.LineNo).HasColumnType("smallint");
        builder.Property(l => l.QtyPerDoor).HasPrecision(12, 4);
        builder.Property(l => l.WastePct).HasPrecision(5, 2);

        // No two lines for the same material (R11). The foreign key to inventory.stock_items (RESTRICT) is added by part 07.
        builder.HasIndex(l => new { l.ProductId, l.StockItemId }).IsUnique();

        // "Where is this material used": the stock delete check (07) and the material requirements.
        builder.HasIndex(l => l.StockItemId);
    }
}
