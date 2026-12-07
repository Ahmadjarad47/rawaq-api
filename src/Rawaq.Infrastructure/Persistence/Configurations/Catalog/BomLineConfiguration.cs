using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Inventory;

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

        // No two lines for the same material (R11). A material is a stock item of part 07: the foreign key (RESTRICT) refuses a delete of a used item.
        builder.HasOne<StockItem>().WithMany().HasForeignKey(l => l.StockItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => new { l.ProductId, l.StockItemId }).IsUnique();

        // "Where is this material used": the stock delete check (07) and the material requirements.
        builder.HasIndex(l => l.StockItemId);
    }
}
