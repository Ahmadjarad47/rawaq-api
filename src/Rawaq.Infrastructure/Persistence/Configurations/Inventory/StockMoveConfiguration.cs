using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Inventory;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Inventory;

internal sealed class StockMoveConfiguration : IEntityTypeConfiguration<StockMove>
{
    public void Configure(EntityTypeBuilder<StockMove> builder)
    {
        var kinds = string.Join(",", KebabCaseEnumConverter<StockMoveKind>.AllTexts.Select(s => $"'{s}'"));
        var sources = string.Join(",", KebabCaseEnumConverter<StockMoveSource>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("stock_moves", Schemas.Inventory, t =>
        {
            t.HasCheckConstraint("ck_stock_moves_kind", $"kind IN ({kinds})");
            t.HasCheckConstraint("ck_stock_moves_source", $"source IN ({sources})");
            t.HasCheckConstraint("ck_stock_moves_qty", "qty >= 0");
            t.HasCheckConstraint("ck_stock_moves_balance_after", "balance_after >= 0");

            // R2/R3: an in adds, an out never adds, an adjust is any difference.
            t.HasCheckConstraint("ck_stock_moves_delta", "(kind = 'in' AND delta > 0) OR (kind = 'out' AND delta <= 0) OR kind = 'adjust'");
        });

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Kind).HasConversion<KebabCaseEnumConverter<StockMoveKind>>().HasMaxLength(8);
        builder.Property(m => m.Source).HasConversion<KebabCaseEnumConverter<StockMoveSource>>().HasMaxLength(16);
        builder.Property(m => m.Qty).HasPrecision(14, 3);
        builder.Property(m => m.Delta).HasPrecision(14, 3);
        builder.Property(m => m.BalanceAfter).HasPrecision(14, 3);
        builder.Property(m => m.OnDate).HasColumnType("date");
        builder.Property(m => m.Ref).HasMaxLength(StockMove.RefMaxLength);
        builder.Property(m => m.Note).HasMaxLength(StockMove.NoteMaxLength);

        builder.HasOne<StockItem>().WithMany().HasForeignKey(m => m.ItemId).OnDelete(DeleteBehavior.Restrict);

        // One item's history by keyset (also the stock item usage counter and the RESTRICT check).
        builder.HasIndex(m => new { m.ItemId, m.At, m.Id }).IsDescending(false, true, true).HasDatabaseName("ix_stock_moves_item_at");

        // The ledger grows for ever and its time only increases: a BRIN index is tiny and enough for a date range.
        builder.HasIndex(m => m.At).HasMethod("brin").HasDatabaseName("brin_stock_moves_at");

        // The newest-first list of every item reads the ledger in the same order (keyset).
        builder.HasIndex(m => new { m.At, m.Id }).IsDescending(true, true).HasDatabaseName("ix_stock_moves_at_id");

        // The moves of one reference (ISS-0009, PO-0014) for the ledger filter.
        builder.HasIndex(m => m.Ref).HasFilter("ref IS NOT NULL").HasDatabaseName("ix_stock_moves_ref");

        // The moves of a voucher or a purchase order (the detail page, the cancel).
        builder.HasIndex(m => m.SourceId).HasFilter("source_id IS NOT NULL").HasDatabaseName("ix_stock_moves_source");
    }
}
