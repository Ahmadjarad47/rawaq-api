using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Inventory;

namespace Rawaq.Infrastructure.Persistence.Configurations.Inventory;

internal sealed class PoLineConfiguration : IEntityTypeConfiguration<PoLine>
{
    public void Configure(EntityTypeBuilder<PoLine> builder)
    {
        builder.ToTable("po_lines", Schemas.Inventory, t =>
        {
            t.HasCheckConstraint("ck_po_lines_qty", "qty > 0");
            t.HasCheckConstraint("ck_po_lines_unit_cost", "unit_cost >= 0");
        });

        builder.HasKey(l => new { l.PoId, l.ItemId });
        builder.Ignore(l => l.LineTotal);
        builder.Property(l => l.Qty).HasPrecision(14, 3);
        builder.Property(l => l.UnitCost).HasPrecision(12, 3);
        builder.Property(l => l.LineNo).HasColumnType("smallint");

        builder.HasOne<StockItem>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        // The quantity on order per item and the stock delete check.
        builder.HasIndex(l => l.ItemId).HasDatabaseName("ix_po_lines_item");
    }
}
