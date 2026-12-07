using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Inventory;

namespace Rawaq.Infrastructure.Persistence.Configurations.Inventory;

internal sealed class VoucherLineConfiguration : IEntityTypeConfiguration<VoucherLine>
{
    public void Configure(EntityTypeBuilder<VoucherLine> builder)
    {
        builder.ToTable("voucher_lines", Schemas.Inventory, t => t.HasCheckConstraint("ck_voucher_lines_qty", "qty > 0"));

        // The lines are merged by item (R9), so the item is part of the key.
        builder.HasKey(l => new { l.VoucherId, l.ItemId });
        builder.Property(l => l.Qty).HasPrecision(14, 3);
        builder.Property(l => l.LineNo).HasColumnType("smallint");

        builder.HasOne<StockItem>().WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);

        // "Is this item used by a voucher": the stock delete check.
        builder.HasIndex(l => l.ItemId).HasDatabaseName("ix_voucher_lines_item");
    }
}
